using Hms.Api.Common;
using Microsoft.AspNetCore.Identity;

namespace Hms.Api.Core;

public class AppUser : IdentityUser<Guid>
{
    public string FullName { get; set; } = "";
}

public class AppRole : IdentityRole<Guid>;

public class Branch : IAudited
{
    public int Id { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string? Address { get; set; }
    public string? Phone { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; }
}

public class Department : IAudited, IBranchOwned
{
    public int Id { get; set; }
    public int BranchId { get; set; }
    public string Name { get; set; } = "";
    public bool IsActive { get; set; } = true;
}

/// <summary>Which branches a login user may access.</summary>
public class UserBranch
{
    public Guid UserId { get; set; }
    public int BranchId { get; set; }
    public bool IsDefault { get; set; }
}

public enum AuditAction { View, Create, Update, Delete, Login }

public class AuditLog
{
    public long Id { get; set; }
    public DateTime OccurredAt { get; set; }
    public Guid? UserId { get; set; }
    public int? BranchId { get; set; }
    public AuditAction Action { get; set; }
    public string EntityName { get; set; } = "";
    public string? EntityId { get; set; }
    public string? OldValues { get; set; }
    public string? NewValues { get; set; }
    public string? IpAddress { get; set; }
}

public class RefreshToken
{
    public long Id { get; set; }
    public Guid UserId { get; set; }
    /// <summary>SHA-256 of the token; the token itself is never stored.</summary>
    public string TokenHash { get; set; } = "";
    public int BranchId { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime ExpiresAt { get; set; }
    public DateTime? RevokedAt { get; set; }
}
