using System.Security.Claims;

namespace Hms.Api.Common;

/// <summary>The caller, as described by the JWT claims. Empty when there is no request (seeding, migrations).</summary>
public interface ICurrentUser
{
    Guid? UserId { get; }
    /// <summary>Branch the user is currently working in.</summary>
    int? BranchId { get; }
    /// <summary>Every branch the user may read or write.</summary>
    int[] BranchIds { get; }
    string? IpAddress { get; }
}

public static class ClaimNames
{
    public const string Subject = "sub";
    public const string Role = "role";
    public const string ActiveBranch = "branch_id";
    public const string Branches = "branches";
}

public sealed class CurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    private ClaimsPrincipal? Principal => accessor.HttpContext?.User;

    public Guid? UserId =>
        Guid.TryParse(Principal?.FindFirstValue(ClaimNames.Subject), out var id) ? id : null;

    public int? BranchId =>
        int.TryParse(Principal?.FindFirstValue(ClaimNames.ActiveBranch), out var id) ? id : null;

    public int[] BranchIds =>
        Principal?.FindAll(ClaimNames.Branches).Select(c => int.Parse(c.Value)).ToArray() ?? [];

    public string? IpAddress => accessor.HttpContext?.Connection.RemoteIpAddress?.ToString();
}
