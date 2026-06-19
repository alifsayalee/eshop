namespace eShop.Subscriptions.API.Services;

/// <summary>
/// Validates — once, then caches — that the configured metered component resolves to a metered-kind
/// component on the configured family (UC2 precondition). Used both by a startup check and as the gate
/// before the first usage call, so usage is never recorded against a misconfigured component, and Maxio
/// isn't re-queried on every request (plan §10 rate-limit note).
/// </summary>
public sealed class MeteredComponentGuard(ILogger<MeteredComponentGuard> logger)
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private bool _validated;

    /// <summary>
    /// Ensures the metered component configuration has been validated against Maxio. Throws
    /// <see cref="MaxioConfigurationException"/> if it is missing, non-metered, or on the wrong family.
    /// </summary>
    public async Task EnsureValidatedAsync(IMaxioBillingClient billing, CancellationToken ct)
    {
        if (_validated)
        {
            return;
        }

        await _gate.WaitAsync(ct);
        try
        {
            if (_validated)
            {
                return;
            }

            await billing.ValidateMeteredComponentAsync(ct);
            _validated = true;
            logger.LogInformation("Metered component configuration validated.");
        }
        finally
        {
            _gate.Release();
        }
    }
}
