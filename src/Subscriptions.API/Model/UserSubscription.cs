namespace eShop.Subscriptions.API.Model;

/// <summary>
/// Local mapping of an eShop user (JWT <c>sub</c>) to the Maxio customer and subscription
/// it owns. Maxio remains the source of truth — this row is eShop's cached view, written
/// only after the provider call succeeds, and lets <c>GET /mine</c> scope results to the
/// authenticated user and enforce ownership on management actions.
/// </summary>
public class UserSubscription
{
    public int Id { get; set; }

    /// <summary>eShop user identity — the JWT <c>sub</c> claim.</summary>
    public required string UserId { get; set; }

    /// <summary>Maxio customer id for this user.</summary>
    public long MaxioCustomerId { get; set; }

    /// <summary>Maxio subscription id.</summary>
    public long MaxioSubscriptionId { get; set; }

    /// <summary>Handle of the product the subscription is currently on.</summary>
    public required string ProductHandle { get; set; }

    /// <summary>Last-known subscription state from Maxio (e.g. active, paused, canceled).</summary>
    public required string State { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}
