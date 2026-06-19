using MaxioAdvancedBilling.Models;

namespace eShop.Subscriptions.API.Services;

// UC3 — plan change (preview + commit) and UC4 — lifecycle transitions.
public partial class MaxioBillingClient
{
    public async Task<SubscriptionDto> GetSubscriptionAsync(long subscriptionId, CancellationToken ct = default)
    {
        try
        {
            var response = await client.Subscriptions.ReadSubscription(subscriptionId, include: null, ct);
            return ToSubscriptionDto(response.Subscription);
        }
        catch (Exception ex) when (ex is not MaxioBillingException)
        {
            throw Normalize(ex, "read subscription");
        }
    }

    public async Task<PlanChangePreviewDto> PreviewPlanChangeAsync(long subscriptionId, string targetHandle, PlanChangeTiming timing, CancellationToken ct = default)
    {
        var current = await GetSubscriptionAsync(subscriptionId, ct);

        // "At renewal" applies the new plan price next period with no proration — nothing to preview from the
        // migration endpoint, so the prorated amount is zero (the new flat price applies from the next period).
        if (timing == PlanChangeTiming.Renewal)
        {
            return new PlanChangePreviewDto(current.ProductHandle, targetHandle, timing, 0, "USD");
        }

        try
        {
            var preview = await client.SubscriptionProducts.PreviewSubscriptionProductMigration(
                subscriptionId,
                new SubscriptionMigrationPreviewRequest
                {
                    Migration = new SubscriptionMigrationPreviewOptions { ProductHandle = targetHandle }
                },
                ct);

            // Maxio returns the credit for unused time as a negative value, so the net prorated amount the
            // customer pays (positive) or is credited (negative) is charge + credit.
            var charge = (int)(preview.Migration.ChargeInCents ?? 0);
            var credit = (int)(preview.Migration.CreditAppliedInCents ?? 0);
            return new PlanChangePreviewDto(current.ProductHandle, targetHandle, timing, charge + credit, "USD");
        }
        catch (Exception ex) when (ex is not MaxioBillingException)
        {
            throw Normalize(ex, "preview plan change");
        }
    }

    public async Task<PlanChangeResultDto> CommitPlanChangeAsync(long subscriptionId, string targetHandle, PlanChangeTiming timing, CancellationToken ct = default)
    {
        var current = await GetSubscriptionAsync(subscriptionId, ct);

        try
        {
            if (timing == PlanChangeTiming.Now)
            {
                // Immediate migration, prorated.
                var migrated = await client.SubscriptionProducts.MigrateSubscriptionProduct(
                    subscriptionId,
                    new SubscriptionProductMigrationRequest
                    {
                        Migration = new SubscriptionProductMigration { ProductHandle = targetHandle }
                    },
                    ct);

                var result = ToSubscriptionDto(migrated.Subscription);
                return new PlanChangeResultDto(subscriptionId, current.ProductHandle, result.ProductHandle, timing, DateTimeOffset.UtcNow);
            }

            // Scheduled change at next renewal, no proration (delayed product change).
            var updated = await client.Subscriptions.UpdateSubscription(
                subscriptionId,
                new UpdateSubscriptionRequest
                {
                    Subscription = new UpdateSubscription
                    {
                        ProductHandle = targetHandle,
                        ProductChangeDelayed = true,
                    }
                },
                ct);

            var effectiveAt = updated.Subscription?.CurrentPeriodEndsAt ?? current.CurrentPeriodEndsAt;
            return new PlanChangeResultDto(subscriptionId, current.ProductHandle, targetHandle, timing, effectiveAt);
        }
        catch (Exception ex) when (ex is not MaxioBillingException)
        {
            throw Normalize(ex, "commit plan change");
        }
    }

    public async Task<LifecycleResultDto> ApplyLifecycleAsync(long subscriptionId, LifecycleAction action, bool endOfPeriod, string? reason, CancellationToken ct = default)
    {
        var before = await GetSubscriptionAsync(subscriptionId, ct);

        try
        {
            switch (action)
            {
                case LifecycleAction.Pause:
                {
                    var r = await client.SubscriptionStatus.PauseSubscription(subscriptionId, body: null, ct);
                    return new LifecycleResultDto(subscriptionId, before.State, StateOf(r), DateTimeOffset.UtcNow);
                }
                case LifecycleAction.Resume:
                {
                    var r = await client.SubscriptionStatus.ResumeSubscription(subscriptionId, calendarBillingResumptionCharge: null, ct);
                    return new LifecycleResultDto(subscriptionId, before.State, StateOf(r), DateTimeOffset.UtcNow);
                }
                case LifecycleAction.Reactivate:
                {
                    var r = await client.SubscriptionStatus.ReactivateSubscription(subscriptionId, body: null, ct);
                    return new LifecycleResultDto(subscriptionId, before.State, StateOf(r), DateTimeOffset.UtcNow);
                }
                case LifecycleAction.Cancel when endOfPeriod:
                {
                    // Defer the actual termination to the period boundary (AC-10).
                    await client.SubscriptionStatus.InitiateDelayedCancellation(
                        subscriptionId,
                        new CancellationRequest
                        {
                            Subscription = new CancellationOptions
                            {
                                CancelAtEndOfPeriod = true,
                                CancellationMessage = reason,
                            }
                        },
                        ct);
                    // Subscription stays active until period end.
                    return new LifecycleResultDto(subscriptionId, before.State, before.State, before.CurrentPeriodEndsAt);
                }
                case LifecycleAction.Cancel:
                {
                    var r = await client.SubscriptionStatus.CancelSubscription(
                        subscriptionId,
                        new CancellationRequest
                        {
                            Subscription = new CancellationOptions { CancellationMessage = reason }
                        },
                        ct);
                    return new LifecycleResultDto(subscriptionId, before.State, StateOf(r), DateTimeOffset.UtcNow);
                }
                default:
                    throw new MaxioBillingException(400, $"Unsupported lifecycle action '{action}'.");
            }
        }
        catch (Exception ex) when (ex is not MaxioBillingException)
        {
            throw Normalize(ex, $"apply lifecycle action {action}");
        }
    }

    private static string StateOf(SubscriptionResponse response) => response.Subscription?.State?.Value ?? "unknown";
}
