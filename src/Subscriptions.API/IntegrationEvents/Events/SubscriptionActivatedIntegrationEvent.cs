namespace eShop.Subscriptions.API.IntegrationEvents.Events;

/// <summary>Published when a customer is enrolled in a plan (UC1, step 6).</summary>
public record SubscriptionActivatedIntegrationEvent(
    string UserId,
    long MaxioCustomerId,
    long SubscriptionId,
    string ProductHandle,
    string State) : IntegrationEvent;
