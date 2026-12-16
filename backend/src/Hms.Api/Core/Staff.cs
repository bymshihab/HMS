using Hms.Api.Common;

namespace Hms.Api.Core;

public enum StaffType { Doctor, Nurse, Receptionist, Billing, Admin, Other }

public class Staff : IAudited, IBranchOwned
{
    public int Id { get; set; }
    /// <summary>The login account, when this person has one.</summary>
    public Guid? UserId { get; set; }
    public int BranchId { get; set; }
    public int? DepartmentId { get; set; }
    public string EmployeeNo { get; set; } = "";
    public string FullName { get; set; } = "";
    public StaffType StaffType { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; }
    public bool IsDeleted { get; set; }
    public byte[] RowVersion { get; set; } = [];

    public Doctor? Doctor { get; set; }
}

public class Doctor : IAudited
{
    public int Id { get; set; }
    public int StaffId { get; set; }
    public Staff Staff { get; set; } = null!;
    public string Specialty { get; set; } = "";
    public string LicenseNo { get; set; } = "";
    public short DefaultSlotMinutes { get; set; } = 15;
}
