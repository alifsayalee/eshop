namespace eShop.Subscriptions.API.IntegrationEvents.Events;

/// <summary>Published when a subscription's lifecycle state changes (UC4, step 3).</summary>
public record SubscriptionStateChangedIntegrationEvent(
    string UserId,
    long SubscriptionId,
    string OldState,
    string NewState) : IntegrationEvent;
