namespace eShop.Subscriptions.API.Infrastructure.Services;

public interface IIdentityService
{
    /// <summary>The eShop user identity — the JWT <c>sub</c> claim (plan §4.4).</summary>
    string? GetUserIdentity();

    string? GetUserName();
}

public class IdentityService(IHttpContextAccessor context) : IIdentityService
{
    public string? GetUserIdentity()
        => context.HttpContext?.User.FindFirst("sub")?.Value;

    public string? GetUserName()
        => context.HttpContext?.User.Identity?.Name;
}
