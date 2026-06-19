using System.Security.Claims;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace eShop.Subscriptions.API.Apis;

public static partial class SubscriptionsApi
{
    public static IEndpointRouteBuilder MapSubscriptionsApi(this IEndpointRouteBuilder app)
    {
        var vApi = app.NewVersionedApi("Subscriptions");
        var api = vApi.MapGroup("api/subscriptions").HasApiVersion(1, 0);

        // UC1 step 1 — anonymous catalog of available plans.
        api.MapGet("/plans", GetPlans)
            .AllowAnonymous()
            .WithName("ListPlans")
            .WithSummary("List subscription plans")
            .WithDescription("Get the catalog of available recurring subscription plans with price and billing interval.")
            .WithTags("Plans");

        // UC1 — subscribe (hero). Authenticated.
        api.MapPost("/", Subscribe)
            .RequireAuthorization()
            .WithName("Subscribe")
            .WithSummary("Subscribe to a plan")
            .WithDescription("Enroll the authenticated user in a recurring plan; ensures a billing-provider customer exists and publishes SubscriptionActivated.")
            .WithTags("Subscriptions");

        // UC1 / UC4 — the authenticated user's own subscriptions.
        api.MapGet("/mine", GetMine)
            .RequireAuthorization()
            .WithName("GetMySubscriptions")
            .WithSummary("List my subscriptions")
            .WithDescription("List the subscriptions owned by the authenticated user.")
            .WithTags("Subscriptions");

        // UC2 — record pay-as-you-go usage against the subscription's metered component.
        api.MapPost("/{subscriptionId:long}/usage", RecordUsage)
            .RequireAuthorization()
            .WithName("RecordUsage")
            .WithSummary("Record metered usage")
            .WithDescription("Record a quantity of usage against the subscription's metered component; the charge accrues to the next renewal invoice.")
            .WithTags("Usage");

        // UC3 — preview the prorated cost of a plan change.
        api.MapPost("/{subscriptionId:long}/plan-change/preview", PreviewPlanChange)
            .RequireAuthorization()
            .WithName("PreviewPlanChange")
            .WithSummary("Preview a plan change")
            .WithDescription("Compute the prorated charge/credit (now) or the next-period price (at renewal) before committing.")
            .WithTags("Plan change");

        // UC3 — commit a plan change.
        api.MapPost("/{subscriptionId:long}/plan-change", CommitPlanChange)
            .RequireAuthorization()
            .WithName("CommitPlanChange")
            .WithSummary("Change plan")
            .WithDescription("Move the subscription to another plan immediately with proration, or scheduled at next renewal; publishes SubscriptionPlanChanged.")
            .WithTags("Plan change");

        // UC4 — lifecycle transition (pause/resume/cancel/reactivate).
        api.MapPost("/{subscriptionId:long}/lifecycle", Lifecycle)
            .RequireAuthorization()
            .WithName("Lifecycle")
            .WithSummary("Lifecycle action")
            .WithDescription("Pause, resume, cancel (immediate or end-of-period) or reactivate the subscription; publishes SubscriptionStateChanged.")
            .WithTags("Lifecycle");

        return app;
    }

    /// <summary>Returns true if the authenticated user owns the subscription, or is an admin (plan §9).</summary>
    internal static async Task<bool> IsOwnedOrAdminAsync(SubscriptionsServices services, ClaimsPrincipal user, string userId, long subscriptionId, CancellationToken ct)
    {
        if (IsAdmin(user))
        {
            return true;
        }

        return await services.Context.UserSubscriptions
            .AnyAsync(s => s.MaxioSubscriptionId == subscriptionId && s.UserId == userId, ct);
    }

    /// <summary>Updates the cached local state for a subscription (if present) after a provider state/plan change.</summary>
    internal static async Task UpdateLocalStateAsync(SubscriptionsServices services, long subscriptionId, string? productHandle, string? state, CancellationToken ct)
    {
        var entity = await services.Context.UserSubscriptions
            .FirstOrDefaultAsync(s => s.MaxioSubscriptionId == subscriptionId, ct);
        if (entity is null)
        {
            return;
        }

        if (productHandle is not null)
        {
            entity.ProductHandle = productHandle;
        }

        if (state is not null)
        {
            entity.State = state;
        }

        entity.UpdatedAt = DateTime.UtcNow;
    }

    /// <summary>Admin placeholder (plan §9): a non-admin may only act on their own subscription.</summary>
    internal static bool IsAdmin(ClaimsPrincipal user)
        => user.IsInRole("admin") || string.Equals(user.FindFirstValue("admin"), "true", StringComparison.OrdinalIgnoreCase);

    [ProducesResponseType<ProblemDetails>(StatusCodes.Status502BadGateway, "application/problem+json")]
    public static async Task<Results<Ok<IReadOnlyList<PlanDto>>, ProblemHttpResult>> GetPlans(
        [AsParameters] SubscriptionsServices services,
        CancellationToken ct)
    {
        try
        {
            var plans = await services.Billing.ListPlansAsync(ct);
            return TypedResults.Ok(plans);
        }
        catch (MaxioBillingException ex)
        {
            return MapBillingError(ex);
        }
    }

    [ProducesResponseType<SubscriptionDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, "application/problem+json")]
    public static async Task<Results<Ok<SubscriptionDto>, ValidationProblem, ProblemHttpResult, UnauthorizedHttpResult>> Subscribe(
        SubscribeRequest request,
        ClaimsPrincipal user,
        [AsParameters] SubscriptionsServices services,
        CancellationToken ct)
    {
        var userId = services.Identity.GetUserIdentity();
        if (string.IsNullOrEmpty(userId))
        {
            return TypedResults.Unauthorized();
        }

        var options = services.Options.Value;

        // AC-14 — validate input before any provider call.
        var productHandle = string.IsNullOrWhiteSpace(request.ProductHandle)
            ? options.DefaultProductHandle
            : request.ProductHandle.Trim();

        if (productHandle != options.DefaultProductHandle && productHandle != options.AlternateProductHandle)
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                [nameof(request.ProductHandle)] = [$"Unknown plan '{productHandle}'. Valid plans: {options.DefaultProductHandle}, {options.AlternateProductHandle}."]
            });
        }

        try
        {
            var (email, firstName, lastName) = DeriveCustomerIdentity(user, userId);

            // Provider is the source of truth — call it before persisting anything (AC-15).
            var customerId = await services.Billing.EnsureCustomerAsync(userId, email, firstName, lastName, ct);
            var subscription = await services.Billing.CreateSubscriptionAsync(customerId, productHandle, request.CouponCode, ct);

            await PersistAndPublishActivationAsync(services, userId, customerId, subscription, ct);

            return TypedResults.Ok(subscription);
        }
        catch (MaxioBillingException ex)
        {
            return MapBillingError(ex);
        }
    }

    [ProducesResponseType<IReadOnlyList<SubscriptionDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status502BadGateway, "application/problem+json")]
    public static async Task<Results<Ok<IReadOnlyList<SubscriptionDto>>, ProblemHttpResult, UnauthorizedHttpResult>> GetMine(
        [AsParameters] SubscriptionsServices services,
        CancellationToken ct)
    {
        var userId = services.Identity.GetUserIdentity();
        if (string.IsNullOrEmpty(userId))
        {
            return TypedResults.Unauthorized();
        }

        try
        {
            // Scope strictly to this user's billing customer (AC-06).
            var customerId = await services.Billing.FindCustomerIdByReferenceAsync(userId, ct);
            if (customerId is null)
            {
                return TypedResults.Ok<IReadOnlyList<SubscriptionDto>>([]);
            }

            var subs = await services.Billing.ListCustomerSubscriptionsAsync(customerId.Value, ct);
            return TypedResults.Ok(subs);
        }
        catch (MaxioBillingException ex)
        {
            return MapBillingError(ex);
        }
    }

    /// <summary>
    /// Upserts the local user→subscription mapping and publishes <see cref="SubscriptionActivatedIntegrationEvent"/>
    /// through the outbox (save mapping + event atomically, then publish).
    /// </summary>
    private static async Task PersistAndPublishActivationAsync(
        SubscriptionsServices services, string userId, long customerId, SubscriptionDto subscription, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var entity = await services.Context.UserSubscriptions
            .FirstOrDefaultAsync(s => s.MaxioSubscriptionId == subscription.Id, ct);

        if (entity is null)
        {
            services.Context.UserSubscriptions.Add(new UserSubscription
            {
                UserId = userId,
                MaxioCustomerId = customerId,
                MaxioSubscriptionId = subscription.Id,
                ProductHandle = subscription.ProductHandle,
                State = subscription.State,
                CreatedAt = now,
                UpdatedAt = now,
            });
        }
        else
        {
            entity.ProductHandle = subscription.ProductHandle;
            entity.State = subscription.State;
            entity.UpdatedAt = now;
        }

        var evt = new SubscriptionActivatedIntegrationEvent(
            userId, customerId, subscription.Id, subscription.ProductHandle, subscription.State);

        await services.EventService.SaveEventAndSubscriptionsContextChangesAsync(evt);
        await services.EventService.PublishThroughEventBusAsync(evt);
    }

    private static (string Email, string FirstName, string LastName) DeriveCustomerIdentity(ClaimsPrincipal user, string userId)
    {
        var email = user.FindFirstValue(ClaimTypes.Email)
                    ?? user.FindFirstValue("email")
                    ?? $"{userId}@eshop.local";

        var fullName = user.FindFirstValue("name") ?? user.Identity?.Name ?? string.Empty;
        var parts = fullName.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var firstName = parts.Length > 0 ? parts[0] : "eShop";
        var lastName = parts.Length > 1 ? parts[1] : "Customer";

        return (email, firstName, lastName);
    }

    /// <summary>Maps a normalized billing error to an HTTP problem: 4xx pass through (e.g. 422 payment/3DS), else 502.</summary>
    private static ProblemHttpResult MapBillingError(MaxioBillingException ex)
    {
        var status = ex.StatusCode switch
        {
            422 => StatusCodes.Status422UnprocessableEntity,
            >= 400 and < 500 => ex.StatusCode,
            _ => StatusCodes.Status502BadGateway,
        };

        return TypedResults.Problem(detail: ex.Message, statusCode: status);
    }
}
