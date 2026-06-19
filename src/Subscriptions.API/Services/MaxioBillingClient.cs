using System.Globalization;
using MaxioAdvancedBilling;
using MaxioAdvancedBilling.Core.ErrorResponse;
using MaxioAdvancedBilling.Models;

namespace eShop.Subscriptions.API.Services;

/// <summary>
/// The single integration point with Maxio Advanced Billing, implemented over the
/// APIMatic-generated <see cref="MaxioAdvancedBillingClient"/> typed clients (no raw HTTP).
/// Normalizes Maxio responses to the service's own contracts and rethrows SDK errors as
/// <see cref="MaxioBillingException"/>.
/// </summary>
public partial class MaxioBillingClient(
    MaxioAdvancedBillingClient client,
    IOptions<MaxioOptions> options,
    ILogger<MaxioBillingClient> logger) : IMaxioBillingClient
{
    private readonly MaxioOptions _options = options.Value;

    private string ProductFamilyIdString => _options.ProductFamilyId.ToString(CultureInfo.InvariantCulture);

    public async Task<IReadOnlyList<PlanDto>> ListPlansAsync(CancellationToken ct = default)
    {
        try
        {
            var products = await client.ProductFamilies.ListProductsForProductFamily(
                ProductFamilyIdString,
                dateField: null,
                filter: null,
                startDate: null,
                endDate: null,
                startDatetime: null,
                endDatetime: null,
                includeArchived: false,
                include: null,
                ct: ct);

            return products
                .Select(pr => pr.Product)
                .Where(p => p is { Handle: not null })
                .Select(ToPlanDto)
                .ToList();
        }
        catch (Exception ex) when (ex is not MaxioBillingException)
        {
            throw Normalize(ex, "list plans");
        }
    }

    private static PlanDto ToPlanDto(Product p) => new(
        Id: (long)(p.Id ?? 0),
        Handle: p.Handle!,
        Name: p.Name ?? p.Handle!,
        PriceInCents: (int)(p.PriceInCents ?? 0),
        Interval: $"{(int)(p.Interval ?? 1)} {p.IntervalUnit?.Value ?? "month"}",
        Currency: "USD");

    /// <summary>
    /// Normalizes any SDK exception to a <see cref="MaxioBillingException"/>, extracting the HTTP
    /// status and body off either a <see cref="RawError"/> (read/list/find/delete ops) or a typed
    /// <see cref="ApiError"/> (create/update ops, which expose the underlying RawError).
    /// </summary>
    private MaxioBillingException Normalize(Exception ex, string operation)
    {
        var status = 502;
        var body = ex.Message;

        // SdkException<TError> is sealed-generic with no common base, so reach the Error via its property.
        var errorValue = ex.GetType().GetProperty("Error")?.GetValue(ex);
        switch (errorValue)
        {
            case RawError raw:
                status = (int)raw.StatusCode;
                body = SafeRead(raw);
                break;
            case ApiError api when api.TryGetRawError(out var raw):
                status = (int)raw.StatusCode;
                body = SafeRead(raw);
                break;
        }

        logger.LogError(ex, "Maxio {Operation} failed with status {Status}: {Body}", operation, status, body);
        return new MaxioBillingException(status, $"Maxio request to {operation} failed (HTTP {status}).", ex);
    }

    private static string SafeRead(RawError raw)
    {
        try { return raw.ReadAsString(); }
        catch { return "<unreadable error body>"; }
    }
}
