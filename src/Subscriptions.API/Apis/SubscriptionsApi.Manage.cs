using System.Security.Claims;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace eShop.Subscriptions.API.Apis;

public static partial class SubscriptionsApi
{
    // ---- UC3: plan change ----

    [ProducesResponseType<PlanChangePreviewDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    public static async Task<Results<Ok<PlanChangePreviewDto>, ValidationProblem, ProblemHttpResult, ForbidHttpResult, UnauthorizedHttpResult>> PreviewPlanChange(
        long subscriptionId,
        PlanChangeRequest request,
        ClaimsPrincipal user,
        [AsParameters] SubscriptionsServices services,
        CancellationToken ct)
    {
        var userId = services.Identity.GetUserIdentity();
        if (string.IsNullOrEmpty(userId))
        {
            return TypedResults.Unauthorized();
        }

        if (ValidateTarget(request.TargetProductHandle, services.Options.Value) is { } validationError)
        {
            return validationError;
        }

        if (!await IsOwnedOrAdminAsync(services, user, userId, subscriptionId, ct))
        {
            return TypedResults.Forbid();
        }

        try
        {
            var preview = await services.Billing.PreviewPlanChangeAsync(subscriptionId, request.TargetProductHandle, request.Timing, ct);
            return TypedResults.Ok(preview);
        }
        catch (MaxioBillingException ex)
        {
            return MapBillingError(ex);
        }
    }

    [ProducesResponseType<PlanChangeResultDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public static async Task<Results<Ok<PlanChangeResultDto>, ValidationProblem, ProblemHttpResult, ForbidHttpResult, UnauthorizedHttpResult>> CommitPlanChange(
        long subscriptionId,
        PlanChangeRequest request,
        ClaimsPrincipal user,
        [AsParameters] SubscriptionsServices services,
        CancellationToken ct)
    {
        var userId = services.Identity.GetUserIdentity();
        if (string.IsNullOrEmpty(userId))
        {
            return TypedResults.Unauthorized();
        }

        if (ValidateTarget(request.TargetProductHandle, services.Options.Value) is { } validationError)
        {
            return validationError;
        }

        if (!await IsOwnedOrAdminAsync(services, user, userId, subscriptionId, ct))
        {
            return TypedResults.Forbid();
        }

        try
        {
            // AC-07b — guard against a stale preview: recompute and compare before committing a "now" change.
            if (request.Timing == PlanChangeTiming.Now && request.ExpectedProratedAmountInCents is { } expected)
            {
                var fresh = await services.Billing.PreviewPlanChangeAsync(subscriptionId, request.TargetProductHandle, request.Timing, ct);
                if (fresh.ProratedAmountInCents != expected)
                {
                    return TypedResults.Problem(
                        detail: $"Stale preview: the prorated amount changed from {expected} to {fresh.ProratedAmountInCents} cents (the billing period likely advanced). Re-preview and confirm again.",
                        statusCode: StatusCodes.Status409Conflict);
                }
            }

            var result = await services.Billing.CommitPlanChangeAsync(subscriptionId, request.TargetProductHandle, request.Timing, ct);

            // For an immediate change the new plan is effective now; for a renewal change the local handle
            // still reflects the current plan until the period rolls over.
            var newLocalHandle = request.Timing == PlanChangeTiming.Now ? result.NewProductHandle : null;
            await UpdateLocalStateAsync(services, subscriptionId, newLocalHandle, state: null, ct);

            var evt = new SubscriptionPlanChangedIntegrationEvent(
                userId, subscriptionId, result.OldProductHandle, result.NewProductHandle, result.Timing.ToString());
            await services.EventService.SaveEventAndSubscriptionsContextChangesAsync(evt);
            await services.EventService.PublishThroughEventBusAsync(evt);

            return TypedResults.Ok(result);
        }
        catch (MaxioBillingException ex)
        {
            return MapBillingError(ex);
        }
    }

    // ---- UC4: lifecycle ----

    [ProducesResponseType<LifecycleResultDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, "application/problem+json")]
    public static async Task<Results<Ok<LifecycleResultDto>, ProblemHttpResult, ForbidHttpResult, UnauthorizedHttpResult>> Lifecycle(
        long subscriptionId,
        LifecycleRequest request,
        ClaimsPrincipal user,
        [AsParameters] SubscriptionsServices services,
        CancellationToken ct)
    {
        var userId = services.Identity.GetUserIdentity();
        if (string.IsNullOrEmpty(userId))
        {
            return TypedResults.Unauthorized();
        }

        if (!await IsOwnedOrAdminAsync(services, user, userId, subscriptionId, ct))
        {
            return TypedResults.Forbid();
        }

        try
        {
            // The provider enforces transition legality (e.g. resume a non-paused subscription → 422).
            var result = await services.Billing.ApplyLifecycleAsync(subscriptionId, request.Action, request.EndOfPeriod, request.Reason, ct);

            await UpdateLocalStateAsync(services, subscriptionId, productHandle: null, state: result.NewState, ct);

            var evt = new SubscriptionStateChangedIntegrationEvent(userId, subscriptionId, result.OldState, result.NewState);
            await services.EventService.SaveEventAndSubscriptionsContextChangesAsync(evt);
            await services.EventService.PublishThroughEventBusAsync(evt);

            return TypedResults.Ok(result);
        }
        catch (MaxioBillingException ex)
        {
            return MapBillingError(ex);
        }
    }

    /// <summary>Validates the plan-change target is a known plan; returns a validation problem if not, else null.</summary>
    private static ValidationProblem? ValidateTarget(string targetHandle, MaxioOptions options)
    {
        if (targetHandle != options.DefaultProductHandle && targetHandle != options.AlternateProductHandle)
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                [nameof(PlanChangeRequest.TargetProductHandle)] = [$"Unknown target plan '{targetHandle}'. Valid plans: {options.DefaultProductHandle}, {options.AlternateProductHandle}."]
            });
        }

        return null;
    }
}
