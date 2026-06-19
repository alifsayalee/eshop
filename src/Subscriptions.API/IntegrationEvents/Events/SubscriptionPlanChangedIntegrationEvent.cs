namespace eShop.Subscriptions.API.IntegrationEvents.Events;

/// <summary>Published when a subscription moves between plans (UC3, step 5).</summary>
public record SubscriptionPlanChangedIntegrationEvent(
    string UserId,
    long SubscriptionId,
    string OldProductHandle,
    string NewProductHandle,
    string Timing) : IntegrationEvent;
