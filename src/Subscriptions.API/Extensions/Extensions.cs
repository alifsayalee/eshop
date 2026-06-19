using eShop.Subscriptions.API.Services;
using MaxioAdvancedBilling;
using MaxioAdvancedBilling.Core.Authentication.Basic;
using MaxioAdvancedBilling.Servers;

public static class Extensions
{
    public static void AddApplicationServices(this IHostApplicationBuilder builder)
    {
        // Typed options for the Maxio integration (secrets via user-secrets / AppHost params — plan §2.3, §6).
        builder.Services.AddOptions<MaxioOptions>()
            .BindConfiguration(MaxioOptions.SectionName);

        // Register the Maxio SDK client through eShop's DI, with Basic auth configured via the
        // SDK's built-in auth options (username = API key, password = "x"). No raw HttpClient.
        var maxio = builder.Configuration.GetSection(MaxioOptions.SectionName).Get<MaxioOptions>() ?? new MaxioOptions();
        builder.Services.AddMaxioAdvancedBillingClient(options =>
        {
            options.Environment = string.Equals(maxio.Environment, "EU", StringComparison.OrdinalIgnoreCase)
                ? ServerEnvironment.Eu
                : ServerEnvironment.Us;
            options.Server.Production.Us.Site = maxio.Subdomain;
            options.Server.Production.Eu.Site = maxio.Subdomain;
            options.BasicAuth = new BasicAuthCredentials { Username = maxio.ApiKey, Password = "x" };
        });

        // The single integration point with the billing provider.
        builder.Services.AddScoped<IMaxioBillingClient, MaxioBillingClient>();

        // UC2 — metered-component validation: cached guard + best-effort startup check.
        builder.Services.AddSingleton<MeteredComponentGuard>();
        builder.Services.AddHostedService<MeteredComponentStartupValidator>();

        // Avoid loading full database config and migrations if startup is being invoked from
        // build-time OpenAPI generation (mirrors Catalog.API).
        if (builder.Environment.IsBuild())
        {
            builder.Services.AddDbContext<SubscriptionsContext>();
            return;
        }

        // Authentication: validate eShop JWTs; all non-anonymous endpoints are [Authorize] (plan §2.4).
        builder.AddDefaultAuthentication();

        builder.AddNpgsqlDbContext<SubscriptionsContext>("subscriptionsdb");

        // REVIEW: This is done for development ease but shouldn't be here in production
        builder.Services.AddMigration<SubscriptionsContext>();

        // Outbox: integration-event log over the SubscriptionsContext (plan §2.5).
        builder.Services.AddTransient<IIntegrationEventLogService, IntegrationEventLogService<SubscriptionsContext>>();
        builder.Services.AddTransient<ISubscriptionIntegrationEventService, SubscriptionIntegrationEventService>();

        builder.AddRabbitMqEventBus("eventbus");

        builder.Services.AddHttpContextAccessor();
        builder.Services.AddTransient<IIdentityService, IdentityService>();
    }
}
