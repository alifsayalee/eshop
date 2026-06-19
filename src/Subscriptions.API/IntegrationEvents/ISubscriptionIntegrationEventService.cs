namespace eShop.Subscriptions.API.IntegrationEvents;

public interface ISubscriptionIntegrationEventService
{
    Task PublishThroughEventBusAsync(IntegrationEvent evt);

    Task SaveEventAndSubscriptionsContextChangesAsync(IntegrationEvent evt);
}
