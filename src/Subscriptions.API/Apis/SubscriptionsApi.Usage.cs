using System.Security.Claims;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace eShop.Subscriptions.API.Apis;

public static partial class SubscriptionsApi
{
    [ProducesResponseType<UsageResultDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, "application/problem+json")]
    public static async Task<Results<Ok<UsageResultDto>, ValidationProblem, ProblemHttpResult, ForbidHttpResult, UnauthorizedHttpResult>> RecordUsage(
        long subscriptionId,
        RecordUsageRequest request,
        ClaimsPrincipal user,
        [AsParameters] SubscriptionsServices services,
        [FromServices] MeteredComponentGuard guard,
        CancellationToken ct)
    {
        var userId = services.Identity.GetUserIdentity();
        if (string.IsNullOrEmpty(userId))
        {
            return TypedResults.Unauthorized();
        }

        // AC-14 — validate input before any provider call.
        if (request.Quantity == 0)
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                [nameof(request.Quantity)] = ["Quantity must be a non-zero integer (negative values correct a prior over-report)."]
            });
        }

        // Ownership: a non-admin may only report usage on their own subscription (plan §9).
        var owned = await services.Context.UserSubscriptions
            .AnyAsync(s => s.MaxioSubscriptionId == subscriptionId && s.UserId == userId, ct);
        if (!owned && !IsAdmin(user))
        {
            return TypedResults.Forbid();
        }

        try
        {
            // UC2 precondition — refuse to record usage against a misconfigured component (no provider call made).
            await guard.EnsureValidatedAsync(services.Billing, ct);

            // AC-12 — idempotent on the caller-supplied key: a duplicate report is dropped, not re-billed.
            if (!string.IsNullOrWhiteSpace(request.IdempotencyKey))
            {
                var already = await services.Context.ProcessedUsageRecords
                    .AnyAsync(r => r.IdempotencyKey == request.IdempotencyKey, ct);
                if (already)
                {
                    var currentTotal = await services.Billing.GetPeriodToDateUsageAsync(subscriptionId, ct);
                    return TypedResults.Ok(new UsageResultDto(
                        subscriptionId, services.Options.Value.MeteredComponentHandle, 0, currentTotal,
                        "Duplicate usage report ignored (idempotent); no additional usage recorded."));
                }
            }

            await services.Billing.RecordUsageAsync(subscriptionId, request.Quantity, request.Memo, ct);

            if (!string.IsNullOrWhiteSpace(request.IdempotencyKey))
            {
                services.Context.ProcessedUsageRecords.Add(new ProcessedUsageRecord
                {
                    IdempotencyKey = request.IdempotencyKey,
                    MaxioSubscriptionId = subscriptionId,
                    Quantity = request.Quantity,
                    CreatedAt = DateTime.UtcNow,
                });
                await services.Context.SaveChangesAsync(ct);
            }

            var total = await services.Billing.GetPeriodToDateUsageAsync(subscriptionId, ct);
            return TypedResults.Ok(new UsageResultDto(
                subscriptionId, services.Options.Value.MeteredComponentHandle, request.Quantity, total,
                "Usage recorded; it will appear on the next renewal invoice."));
        }
        catch (MaxioConfigurationException ex)
        {
            // Clear configuration error; no usage was sent to the provider.
            return TypedResults.Problem(detail: ex.Message, statusCode: StatusCodes.Status500InternalServerError);
        }
        catch (MaxioBillingException ex)
        {
            return MapBillingError(ex);
        }
    }
}
