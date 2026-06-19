namespace eShop.Subscriptions.API.Services;

/// <summary>
/// The single integration point with Maxio Advanced Billing. Every Maxio call in the service
/// goes through here; nothing else talks to the provider directly (plan §4.2). Implemented over
/// the APIMatic-generated <c>MaxioAdvancedBillingClient</c> typed clients — no raw HTTP — and it
/// normalizes results to the service's own contracts and throws <see cref="MaxioBillingException"/>.
/// </summary>
public interface IMaxioBillingClient
{
    /// <summary>UC1 step 1 — the catalog of subscribable plans in the configured product family.</summary>
    Task<IReadOnlyList<PlanDto>> ListPlansAsync(CancellationToken ct = default);

    /// <summary>
    /// UC1 step 3 — identify or register the Maxio customer for an eShop user, keyed idempotently
    /// on the eShop identity <paramref name="userReference"/> (the JWT <c>sub</c>). Returns the
    /// Maxio customer id; never creates a duplicate for the same reference (AC-03).
    /// </summary>
    Task<long> EnsureCustomerAsync(string userReference, string email, string firstName, string lastName, CancellationToken ct = default);

    /// <summary>UC1 step 4 — enroll a customer in a plan, optionally with a coupon.</summary>
    Task<SubscriptionDto> CreateSubscriptionAsync(long customerId, string productHandle, string? couponCode, CancellationToken ct = default);

    /// <summary>UC1 / UC4 read-back — list a customer's subscriptions (used to scope <c>GET /mine</c>).</summary>
    Task<IReadOnlyList<SubscriptionDto>> ListCustomerSubscriptionsAsync(long customerId, CancellationToken ct = default);

    /// <summary>Resolve a Maxio customer id from the eShop identity reference, or null if none exists yet.</summary>
    Task<long?> FindCustomerIdByReferenceAsync(string userReference, CancellationToken ct = default);

    /// <summary>
    /// UC2 precondition — verify the configured metered component exists, is of metered kind, and is on
    /// the configured product family. Throws <see cref="MaxioConfigurationException"/> otherwise.
    /// </summary>
    Task ValidateMeteredComponentAsync(CancellationToken ct = default);

    /// <summary>UC2 step 2 — record a quantity of usage against the metered component on a subscription.</summary>
    Task RecordUsageAsync(long subscriptionId, int quantity, string? memo, CancellationToken ct = default);

    /// <summary>UC2 step 3 — the period-to-date recorded usage total for the subscription's metered component.</summary>
    Task<int> GetPeriodToDateUsageAsync(long subscriptionId, CancellationToken ct = default);

    /// <summary>Read a single subscription (state, product, period dates).</summary>
    Task<SubscriptionDto> GetSubscriptionAsync(long subscriptionId, CancellationToken ct = default);

    /// <summary>UC3 step 2 — preview the cost of moving to <paramref name="targetHandle"/> at the chosen timing.</summary>
    Task<PlanChangePreviewDto> PreviewPlanChangeAsync(long subscriptionId, string targetHandle, PlanChangeTiming timing, CancellationToken ct = default);

    /// <summary>UC3 step 4 — commit the plan change: immediately with proration, or scheduled at next renewal.</summary>
    Task<PlanChangeResultDto> CommitPlanChangeAsync(long subscriptionId, string targetHandle, PlanChangeTiming timing, CancellationToken ct = default);

    /// <summary>UC4 — apply a lifecycle transition (pause/resume/cancel/reactivate) to a subscription.</summary>
    Task<LifecycleResultDto> ApplyLifecycleAsync(long subscriptionId, LifecycleAction action, bool endOfPeriod, string? reason, CancellationToken ct = default);
}
