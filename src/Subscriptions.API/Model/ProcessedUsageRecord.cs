namespace eShop.Subscriptions.API.Model;

/// <summary>
/// Records a usage report that has already been sent to Maxio, keyed by a caller-supplied
/// idempotency key. Lets the service drop duplicate usage reports (e.g. event-bus redelivery)
/// so the customer is never double-billed (UC2 / AC-12).
/// </summary>
public class ProcessedUsageRecord
{
    public int Id { get; set; }

    /// <summary>Caller-supplied idempotency key (e.g. the originating event id).</summary>
    public required string IdempotencyKey { get; set; }

    public long MaxioSubscriptionId { get; set; }

    public int Quantity { get; set; }

    public DateTime CreatedAt { get; set; }
}
