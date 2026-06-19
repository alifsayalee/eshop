using System.Globalization;
using MaxioAdvancedBilling.Models;
using MaxioAdvancedBilling.Models.AnyOf;
using MaxioAdvancedBilling.Models.Enums;

namespace eShop.Subscriptions.API.Services;

// UC2 — Pay-as-you-go usage: component validation, usage recording, period-to-date read-back.
public partial class MaxioBillingClient
{
    public async Task ValidateMeteredComponentAsync(CancellationToken ct = default)
    {
        Component component;
        try
        {
            var response = await client.Components.ReadComponent(
                _options.ProductFamilyId,
                _options.MeteredComponentId.ToString(CultureInfo.InvariantCulture),
                ct);
            component = response.Component;
        }
        catch (Exception ex) when (ex is not MaxioBillingException)
        {
            var normalized = Normalize(ex, "read metered component");
            throw new MaxioConfigurationException(
                $"Configured metered component '{_options.MeteredComponentHandle}' (id {_options.MeteredComponentId}) could not be read from Maxio (HTTP {normalized.StatusCode}). Usage cannot be recorded.");
        }

        if (component.Kind != ComponentKind.MeteredComponent)
        {
            throw new MaxioConfigurationException(
                $"Configured component '{_options.MeteredComponentHandle}' is of kind '{component.Kind?.Value ?? "unknown"}', not metered. Usage cannot be recorded.");
        }

        if (component.ProductFamilyId is { } familyId && (long)familyId != _options.ProductFamilyId)
        {
            throw new MaxioConfigurationException(
                $"Configured component '{_options.MeteredComponentHandle}' is on product family {(long)familyId}, not the configured family {_options.ProductFamilyId}. Usage cannot be recorded.");
        }
    }

    public async Task RecordUsageAsync(long subscriptionId, int quantity, string? memo, CancellationToken ct = default)
    {
        try
        {
            await client.SubscriptionComponents.CreateUsage(
                SubscriptionIdOrReference.Double(subscriptionId),
                ComponentIdModel.Double(_options.MeteredComponentId),
                new CreateUsageRequest
                {
                    Usage = new CreateUsage
                    {
                        Quantity = quantity,
                        Memo = memo,
                    }
                },
                ct);
        }
        catch (Exception ex) when (ex is not MaxioBillingException)
        {
            throw Normalize(ex, "record usage");
        }
    }

    public async Task<int> GetPeriodToDateUsageAsync(long subscriptionId, CancellationToken ct = default)
    {
        try
        {
            var usages = await client.SubscriptionComponents.ListUsages(
                SubscriptionIdOrReference.Double(subscriptionId),
                ComponentIdModel.Double(_options.MeteredComponentId),
                sinceId: null,
                maxId: null,
                sinceDate: null,
                untilDate: null,
                perPage: 200,
                ct: ct);

            double total = 0;
            foreach (var u in usages)
            {
                if (u.Usage.Quantity is { } q && q.TryGetDouble(out var d))
                {
                    total += d;
                }
                else if (u.Usage.Quantity is { } qs && qs.TryGetString(out var s)
                         && double.TryParse(s, NumberStyles.Any, CultureInfo.InvariantCulture, out var parsed))
                {
                    total += parsed;
                }
            }

            return (int)Math.Max(0, total);
        }
        catch (Exception ex) when (ex is not MaxioBillingException)
        {
            throw Normalize(ex, "list usages");
        }
    }
}
