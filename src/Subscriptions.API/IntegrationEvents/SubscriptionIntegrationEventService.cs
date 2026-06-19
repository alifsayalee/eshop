namespace eShop.Subscriptions.API.IntegrationEvents;

public sealed class SubscriptionIntegrationEventService(
    ILogger<SubscriptionIntegrationEventService> logger,
    IEventBus eventBus,
    SubscriptionsContext subscriptionsContext,
    IIntegrationEventLogService integrationEventLogService)
    : ISubscriptionIntegrationEventService, IDisposable
{
    private volatile bool disposedValue;

    public async Task PublishThroughEventBusAsync(IntegrationEvent evt)
    {
        try
        {
            logger.LogInformation("Publishing integration event: {IntegrationEventId_published} - ({@IntegrationEvent})", evt.Id, evt);

            await integrationEventLogService.MarkEventAsInProgressAsync(evt.Id);
            await eventBus.PublishAsync(evt);
            await integrationEventLogService.MarkEventAsPublishedAsync(evt.Id);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error Publishing integration event: {IntegrationEventId} - ({@IntegrationEvent})", evt.Id, evt);
            await integrationEventLogService.MarkEventAsFailedAsync(evt.Id);
        }
    }

    public async Task SaveEventAndSubscriptionsContextChangesAsync(IntegrationEvent evt)
    {
        logger.LogInformation("SubscriptionIntegrationEventService - Saving changes and integrationEvent: {IntegrationEventId}", evt.Id);

        // Atomicity between the local subscription mapping and the IntegrationEventLog via a local transaction.
        await ResilientTransaction.New(subscriptionsContext).ExecuteAsync(async () =>
        {
            await subscriptionsContext.SaveChangesAsync();
            await integrationEventLogService.SaveEventAsync(evt, subscriptionsContext.Database.CurrentTransaction);
        });
    }

    private void Dispose(bool disposing)
    {
        if (!disposedValue)
        {
            if (disposing)
            {
                (integrationEventLogService as IDisposable)?.Dispose();
            }

            disposedValue = true;
        }
    }

    public void Dispose()
    {
        Dispose(disposing: true);
        GC.SuppressFinalize(this);
    }
}
