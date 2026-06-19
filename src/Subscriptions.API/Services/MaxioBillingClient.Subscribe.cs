using MaxioAdvancedBilling.Models;
using MaxioAdvancedBilling.Models.Enums;

namespace eShop.Subscriptions.API.Services;

// UC1 — Subscribe: customer identification/registration, enrollment, and read-back.
public partial class MaxioBillingClient
{
    public async Task<long?> FindCustomerIdByReferenceAsync(string userReference, CancellationToken ct = default)
    {
        try
        {
            var existing = await client.Customers.ReadCustomerByReference(userReference, ct);
            return existing.Customer.Id is { } id ? (long)id : null;
        }
        catch (Exception ex) when (ex is not MaxioBillingException)
        {
            var normalized = Normalize(ex, "look up customer by reference");
            if (normalized.StatusCode == 404)
            {
                return null;
            }

            throw normalized;
        }
    }

    public async Task<long> EnsureCustomerAsync(string userReference, string email, string firstName, string lastName, CancellationToken ct = default)
    {
        // Idempotent on the eShop identity reference — never create a duplicate (AC-03).
        var existingId = await FindCustomerIdByReferenceAsync(userReference, ct);
        if (existingId is { } id)
        {
            logger.LogInformation("Reusing Maxio customer {CustomerId} for reference {Reference}", id, userReference);
            return id;
        }

        try
        {
            var created = await client.Customers.CreateCustomer(
                new CreateCustomerRequest
                {
                    Customer = new CreateCustomer
                    {
                        FirstName = firstName,
                        LastName = lastName,
                        Email = email,
                        Reference = userReference,
                    }
                },
                ct);

            var newId = (long)(created.Customer.Id ?? 0);
            logger.LogInformation("Created Maxio customer {CustomerId} for reference {Reference}", newId, userReference);
            return newId;
        }
        catch (Exception ex) when (ex is not MaxioBillingException)
        {
            throw Normalize(ex, "create customer");
        }
    }

    public async Task<SubscriptionDto> CreateSubscriptionAsync(long customerId, string productHandle, string? couponCode, CancellationToken ct = default)
    {
        try
        {
            var response = await client.Subscriptions.CreateSubscription(
                new CreateSubscriptionRequest
                {
                    Subscription = new CreateSubscription
                    {
                        CustomerId = customerId,
                        ProductHandle = productHandle,
                        CouponCode = string.IsNullOrWhiteSpace(couponCode) ? null : couponCode,
                        // Demo plans have "requires payment method = off"; bill by invoice (remittance) so the
                        // signup balance is invoiced rather than charged, letting the demo subscribe card-free
                        // (plan §1.3). The flat fee + any UC2 usage then accrue to the next renewal invoice.
                        PaymentCollectionMethod = CollectionMethod.Remittance,
                    }
                },
                ct);

            return ToSubscriptionDto(response.Subscription);
        }
        catch (Exception ex) when (ex is not MaxioBillingException)
        {
            throw Normalize(ex, "create subscription");
        }
    }

    public async Task<IReadOnlyList<SubscriptionDto>> ListCustomerSubscriptionsAsync(long customerId, CancellationToken ct = default)
    {
        try
        {
            var subs = await client.Customers.ListCustomerSubscriptions(customerId, ct);
            return subs.Select(s => ToSubscriptionDto(s.Subscription)).ToList();
        }
        catch (Exception ex) when (ex is not MaxioBillingException)
        {
            throw Normalize(ex, "list customer subscriptions");
        }
    }

    internal static SubscriptionDto ToSubscriptionDto(Subscription? s)
    {
        if (s is null)
        {
            return new SubscriptionDto(0, string.Empty, string.Empty, "unknown", null, null, null);
        }

        return new SubscriptionDto(
            Id: (long)(s.Id ?? 0),
            ProductHandle: s.Product?.Handle ?? string.Empty,
            ProductName: s.Product?.Name ?? s.Product?.Handle ?? string.Empty,
            State: s.State?.Value ?? "unknown",
            TotalRevenueInCents: s.TotalRevenueInCents,
            CurrentPeriodEndsAt: s.CurrentPeriodEndsAt,
            NextAssessmentAt: s.NextAssessmentAt);
    }
}
