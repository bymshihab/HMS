namespace Hms.Api.Common;

/// <summary>Entity whose creates, updates and deletes are written to the audit log.</summary>
public interface IAudited { }

/// <summary>Entity whose CreatedAt/CreatedBy/UpdatedAt/UpdatedBy are filled by the DbContext.</summary>
public interface IStamped
{
    DateTime CreatedAt { get; set; }
    Guid? CreatedBy { get; set; }
    DateTime? UpdatedAt { get; set; }
    Guid? UpdatedBy { get; set; }
}

/// <summary>Entity owned by one branch. The DbContext filters reads and rejects writes outside the user's branches.</summary>
public interface IBranchOwned
{
    int BranchId { get; }
}
