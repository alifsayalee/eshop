using eShop.Subscriptions.API.Services;
using Microsoft.AspNetCore.Mvc;

namespace eShop.Subscriptions.API.Model;

/// <summary>
/// Aggregator of the per-request dependencies the endpoints need, injected via
/// <c>[AsParameters]</c> (mirrors <c>Catalog.API</c>'s <c>CatalogServices</c>). Bundles the
/// DbContext, the single billing-provider client, the outbox event service, identity, options
/// and logger.
/// </summary>
public class SubscriptionsServices(
    SubscriptionsContext context,
    [FromServices] IMaxioBillingClient billing,
    [FromServices] ISubscriptionIntegrationEventService eventService,
    [FromServices] IIdentityService identity,
    IOptions<MaxioOptions> options,
    ILogger<SubscriptionsServices> logger)
{
    public SubscriptionsContext Context { get; } = context;
    public IMaxioBillingClient Billing { get; } = billing;
    public ISubscriptionIntegrationEventService EventService { get; } = eventService;
    public IIdentityService Identity { get; } = identity;
    public IOptions<MaxioOptions> Options { get; } = options;
    public ILogger<SubscriptionsServices> Logger { get; } = logger;
}
