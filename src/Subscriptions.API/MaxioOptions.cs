namespace eShop.Subscriptions.API;

/// <summary>
/// Typed configuration for the Maxio Advanced Billing integration.
/// Bound from configuration via <c>BindConfiguration(nameof(MaxioOptions))</c>.
/// Secrets (the API key) flow in through .NET user-secrets locally or AppHost
/// parameters at runtime — never hardcoded. See plan §6.
/// </summary>
public class MaxioOptions
{
    /// <summary>Configuration section name (matches the user-secrets keys in plan §6, e.g. <c>Maxio:ApiKey</c>).</summary>
    public const string SectionName = "Maxio";

    /// <summary>Maxio Chargify API key. Used as the Basic-auth username (password is the literal "x").</summary>
    public string ApiKey { get; set; } = string.Empty;

    /// <summary>The Maxio site subdomain, e.g. <c>apimatic-hackathon</c>.</summary>
    public string Subdomain { get; set; } = string.Empty;

    /// <summary>Server environment: <c>US</c> (default) or <c>EU</c>.</summary>
    public string Environment { get; set; } = "US";

    // --- Seeded demo entities (handles are stable; IDs assigned by Maxio at creation) ---

    public string ProductFamilyHandle { get; set; } = "eshop-subscribe";
    public long ProductFamilyId { get; set; }

    public string DefaultProductHandle { get; set; } = "eshop-pro";
    public long DefaultProductId { get; set; }

    public string AlternateProductHandle { get; set; } = "basic-plan";
    public long AlternateProductId { get; set; }

    public string MeteredComponentHandle { get; set; } = "api-call";
    public long MeteredComponentId { get; set; }
}
