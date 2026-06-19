namespace eShop.Subscriptions.API.Services;

/// <summary>
/// Normalized error surfaced by <see cref="IMaxioBillingClient"/>. The billing client is the
/// single integration point with Maxio; it catches the SDK's <c>SdkException&lt;TError&gt;</c>
/// (typed or <c>RawError</c>) and rethrows this so the rest of the service never depends on
/// SDK error shapes. <see cref="StatusCode"/> is the HTTP status Maxio returned (or 502 when
/// the call could not be completed at all).
/// </summary>
public sealed class MaxioBillingException(int statusCode, string message, Exception? inner = null)
    : Exception(message, inner)
{
    public int StatusCode { get; } = statusCode;

    /// <summary>True when Maxio rejected the request (4xx) rather than failing upstream.</summary>
    public bool IsClientError => StatusCode is >= 400 and < 500;
}
