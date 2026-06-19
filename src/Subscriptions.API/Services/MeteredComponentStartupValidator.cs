namespace eShop.Subscriptions.API.Services;

/// <summary>
/// Runs the UC2 metered-component validation once at service startup. Best-effort: a failure is logged
/// as an error but does not crash the service — the usage endpoint re-checks via <see cref="MeteredComponentGuard"/>
/// and refuses to record usage if the component is still misconfigured.
/// </summary>
public sealed class MeteredComponentStartupValidator(
    IServiceProvider services,
    MeteredComponentGuard guard,
    ILogger<MeteredComponentStartupValidator> logger) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        try
        {
            using var scope = services.CreateScope();
            var billing = scope.ServiceProvider.GetRequiredService<IMaxioBillingClient>();
            await guard.EnsureValidatedAsync(billing, cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Startup validation of the metered component failed; usage recording will be refused until the configuration is corrected.");
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
