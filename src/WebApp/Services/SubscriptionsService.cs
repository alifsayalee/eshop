using System.Net.Http.Json;

namespace eShop.WebApp.Services;

/// <summary>
/// Typed client for the Subscriptions API. Registered with <c>.AddApiVersion(1.0).AddAuthToken()</c>
/// so the user's bearer is forwarded (plan §2.4 / §4.2).
/// </summary>
public class SubscriptionsService(HttpClient httpClient)
{
    private const string BaseUrl = "api/subscriptions";

    public async Task<PlanDto[]> GetPlans()
        => (await httpClient.GetFromJsonAsync<PlanDto[]>($"{BaseUrl}/plans"))!;

    public async Task<SubscriptionDto[]> GetMine()
        => (await httpClient.GetFromJsonAsync<SubscriptionDto[]>($"{BaseUrl}/mine"))!;

    public async Task<(bool Success, SubscriptionDto? Subscription, string? Error)> Subscribe(string? productHandle, string? couponCode)
    {
        var response = await httpClient.PostAsJsonAsync($"{BaseUrl}/", new SubscribeRequest(productHandle, couponCode));
        if (response.IsSuccessStatusCode)
        {
            return (true, await response.Content.ReadFromJsonAsync<SubscriptionDto>(), null);
        }

        return (false, null, await ReadProblem(response));
    }

    public async Task<PlanChangePreviewDto?> PreviewPlanChange(long subscriptionId, string targetHandle, PlanChangeTiming timing)
    {
        var response = await httpClient.PostAsJsonAsync($"{BaseUrl}/{subscriptionId}/plan-change/preview",
            new PlanChangeRequest(targetHandle, timing, null));
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<PlanChangePreviewDto>();
    }

    public async Task<(bool Success, PlanChangeResultDto? Result, string? Error)> ChangePlan(
        long subscriptionId, string targetHandle, PlanChangeTiming timing, int? expectedProratedAmountInCents)
    {
        var response = await httpClient.PostAsJsonAsync($"{BaseUrl}/{subscriptionId}/plan-change",
            new PlanChangeRequest(targetHandle, timing, expectedProratedAmountInCents));
        if (response.IsSuccessStatusCode)
        {
            return (true, await response.Content.ReadFromJsonAsync<PlanChangeResultDto>(), null);
        }

        return (false, null, await ReadProblem(response));
    }

    public async Task<(bool Success, LifecycleResultDto? Result, string? Error)> Lifecycle(
        long subscriptionId, LifecycleAction action, bool endOfPeriod, string? reason)
    {
        var response = await httpClient.PostAsJsonAsync($"{BaseUrl}/{subscriptionId}/lifecycle",
            new LifecycleRequest(action, endOfPeriod, reason));
        if (response.IsSuccessStatusCode)
        {
            return (true, await response.Content.ReadFromJsonAsync<LifecycleResultDto>(), null);
        }

        return (false, null, await ReadProblem(response));
    }

    public async Task<(bool Success, UsageResultDto? Result, string? Error)> RecordUsage(
        long subscriptionId, int quantity, string? memo)
    {
        var response = await httpClient.PostAsJsonAsync($"{BaseUrl}/{subscriptionId}/usage",
            new RecordUsageRequest(quantity, memo, Guid.NewGuid().ToString()));
        if (response.IsSuccessStatusCode)
        {
            return (true, await response.Content.ReadFromJsonAsync<UsageResultDto>(), null);
        }

        return (false, null, await ReadProblem(response));
    }

    private static async Task<string> ReadProblem(HttpResponseMessage response)
    {
        try
        {
            var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>();
            return problem?.Detail ?? $"Request failed ({(int)response.StatusCode}).";
        }
        catch
        {
            return $"Request failed ({(int)response.StatusCode}).";
        }
    }

    private record ProblemResponse(string? Title, string? Detail, int? Status);
}

// ---- Client-side DTOs (mirror the Subscriptions API contracts) ----

public record PlanDto(long Id, string Handle, string Name, int PriceInCents, string Interval, string Currency)
{
    public string FormattedPrice => $"${PriceInCents / 100m:0.00}";
}

public record SubscribeRequest(string? ProductHandle, string? CouponCode);

public record SubscriptionDto(
    long Id, string ProductHandle, string ProductName, string State,
    decimal? TotalRevenueInCents, DateTimeOffset? CurrentPeriodEndsAt, DateTimeOffset? NextAssessmentAt);

public enum PlanChangeTiming { Now, Renewal }

public record PlanChangeRequest(string TargetProductHandle, PlanChangeTiming Timing, int? ExpectedProratedAmountInCents);

public record PlanChangePreviewDto(
    string CurrentProductHandle, string TargetProductHandle, PlanChangeTiming Timing,
    int ProratedAmountInCents, string Currency)
{
    public string FormattedProration => $"${ProratedAmountInCents / 100m:0.00}";
}

public record PlanChangeResultDto(
    long SubscriptionId, string OldProductHandle, string NewProductHandle, PlanChangeTiming Timing, DateTimeOffset? EffectiveAt);

public enum LifecycleAction { Pause, Resume, Cancel, Reactivate }

public record LifecycleRequest(LifecycleAction Action, bool EndOfPeriod, string? Reason);

public record LifecycleResultDto(long SubscriptionId, string OldState, string NewState, DateTimeOffset? EffectiveAt);

public record RecordUsageRequest(int Quantity, string? Memo, string? IdempotencyKey);

public record UsageResultDto(long SubscriptionId, string ComponentHandle, int RecordedQuantity, int PeriodToDateTotal, string Message);
