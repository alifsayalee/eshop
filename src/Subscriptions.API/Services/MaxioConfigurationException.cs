namespace eShop.Subscriptions.API.Services;

/// <summary>
/// Thrown when the integration's configuration doesn't line up with the billing provider — e.g. the
/// configured metered component handle is missing, is not of metered kind, or is on the wrong product
/// family (UC2 precondition). The service refuses to record usage and surfaces this as a clear
/// configuration error; no usage is sent to the provider.
/// </summary>
public sealed class MaxioConfigurationException(string message) : Exception(message);
