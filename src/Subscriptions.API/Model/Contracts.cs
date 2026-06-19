namespace eShop.Subscriptions.API.Model;

// ---------------------------------------------------------------------------
// Normalized API/billing-client contracts. These are the shapes the service
// exposes and that the billing client (the single Maxio integration point)
// returns — deliberately decoupled from the SDK's own models.
// ---------------------------------------------------------------------------

/// <summary>A subscribable recurring plan (UC1, step 1).</summary>
public record PlanDto(
    long Id,
    string Handle,
    string Name,
    int PriceInCents,
    string Interval,
    string Currency)
{
    public string FormattedPrice => $"{PriceInCents / 100m:0.00} {Currency}";
}

/// <summary>Request body for UC1 subscribe.</summary>
public record SubscribeRequest(string? ProductHandle, string? CouponCode);

/// <summary>Read-back view of a subscription (UC1 success state / GET /mine).</summary>
public record SubscriptionDto(
    long Id,
    string ProductHandle,
    string ProductName,
    string State,
    decimal? TotalRevenueInCents,
    DateTimeOffset? CurrentPeriodEndsAt,
    DateTimeOffset? NextAssessmentAt);

/// <summary>Request body for UC2 usage reporting.</summary>
public record RecordUsageRequest(int Quantity, string? Memo, string? IdempotencyKey);

/// <summary>Result of UC2 usage reporting.</summary>
public record UsageResultDto(
    long SubscriptionId,
    string ComponentHandle,
    int RecordedQuantity,
    int PeriodToDateTotal,
    string Message);

/// <summary>When a plan change takes effect (UC3).</summary>
public enum PlanChangeTiming
{
    /// <summary>Apply immediately, with proration.</summary>
    Now,
    /// <summary>Defer to the next renewal, without proration.</summary>
    Renewal
}

/// <summary>Request body for UC3 plan change preview/commit.</summary>
/// <param name="ExpectedProratedAmountInCents">
/// Optional — the proration the client previewed. On commit, if a fresh preview no longer matches this,
/// the request is rejected as a stale preview (AC-07b) rather than silently charging a different amount.
/// </param>
public record PlanChangeRequest(string TargetProductHandle, PlanChangeTiming Timing, int? ExpectedProratedAmountInCents = null);

/// <summary>Proration preview for a plan change (UC3, step 2).</summary>
public record PlanChangePreviewDto(
    string CurrentProductHandle,
    string TargetProductHandle,
    PlanChangeTiming Timing,
    int ProratedAmountInCents,
    string Currency)
{
    public string FormattedProration => $"{ProratedAmountInCents / 100m:0.00} {Currency}";
}

/// <summary>Result of a committed UC3 plan change.</summary>
public record PlanChangeResultDto(
    long SubscriptionId,
    string OldProductHandle,
    string NewProductHandle,
    PlanChangeTiming Timing,
    DateTimeOffset? EffectiveAt);

/// <summary>Lifecycle actions (UC4).</summary>
public enum LifecycleAction
{
    Pause,
    Resume,
    Cancel,
    Reactivate
}

/// <summary>Request body for UC4 lifecycle transition.</summary>
public record LifecycleRequest(LifecycleAction Action, bool EndOfPeriod, string? Reason);

/// <summary>Result of a UC4 lifecycle transition.</summary>
public record LifecycleResultDto(
    long SubscriptionId,
    string OldState,
    string NewState,
    DateTimeOffset? EffectiveAt);
