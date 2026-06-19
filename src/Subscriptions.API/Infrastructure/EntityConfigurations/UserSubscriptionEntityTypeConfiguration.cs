namespace eShop.Subscriptions.API.Infrastructure.EntityConfigurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

class UserSubscriptionEntityTypeConfiguration : IEntityTypeConfiguration<UserSubscription>
{
    public void Configure(EntityTypeBuilder<UserSubscription> builder)
    {
        builder.ToTable("UserSubscriptions");

        builder.HasKey(s => s.Id);

        builder.Property(s => s.UserId).IsRequired();
        builder.Property(s => s.ProductHandle).IsRequired();
        builder.Property(s => s.State).IsRequired();

        builder.HasIndex(s => s.UserId);
        builder.HasIndex(s => s.MaxioSubscriptionId).IsUnique();
    }
}

class ProcessedUsageRecordEntityTypeConfiguration : IEntityTypeConfiguration<ProcessedUsageRecord>
{
    public void Configure(EntityTypeBuilder<ProcessedUsageRecord> builder)
    {
        builder.ToTable("ProcessedUsageRecords");

        builder.HasKey(r => r.Id);

        builder.Property(r => r.IdempotencyKey).IsRequired();
        builder.HasIndex(r => r.IdempotencyKey).IsUnique();
    }
}
