namespace eShop.Subscriptions.API.Infrastructure;

using eShop.Subscriptions.API.Infrastructure.EntityConfigurations;

/// <remarks>
/// Add migrations using the following command inside the 'Subscriptions.API' project directory:
///
/// dotnet ef migrations add --context SubscriptionsContext [migration-name]
/// </remarks>
public class SubscriptionsContext : DbContext
{
    public SubscriptionsContext(DbContextOptions<SubscriptionsContext> options) : base(options)
    {
    }

    public required DbSet<UserSubscription> UserSubscriptions { get; set; }
    public required DbSet<ProcessedUsageRecord> ProcessedUsageRecords { get; set; }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        builder.ApplyConfiguration(new UserSubscriptionEntityTypeConfiguration());
        builder.ApplyConfiguration(new ProcessedUsageRecordEntityTypeConfiguration());

        // Add the outbox table to this context (durable integration-event publishing).
        builder.UseIntegrationEventLogs();
    }
}
