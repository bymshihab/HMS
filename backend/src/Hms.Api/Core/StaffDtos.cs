using System.ComponentModel.DataAnnotations;

namespace Hms.Api.Core;

public record DoctorInput(
    [Required, StringLength(100)] string Specialty,
    [Required, StringLength(50)] string LicenseNo,
    [Range(5, 120)] short DefaultSlotMinutes = 15);

public record LoginInput([Required, EmailAddress] string Email, [Required] string Password);

public record StaffInput(
    [Required, StringLength(30)] string EmployeeNo,
    [Required, StringLength(150)] string FullName,
    StaffType StaffType,
    [StringLength(30)] string? Phone,
    [EmailAddress, StringLength(200)] string? Email,
    int? DepartmentId,
    DoctorInput? Doctor);

/// <summary>Creating staff can also create their login; the role follows the staff type.</summary>
public record CreateStaffRequest(StaffInput Staff, LoginInput? Login);

public record UpdateStaffRequest(StaffInput Staff, bool IsActive, [Required] byte[] RowVersion);

public record DoctorDto(int Id, string Specialty, string LicenseNo, short DefaultSlotMinutes);

public record StaffDto(
    int Id, string EmployeeNo, string FullName, StaffType StaffType, string? Phone, string? Email,
    int? DepartmentId, bool IsActive, bool HasLogin, DoctorDto? Doctor, byte[] RowVersion);

/// <summary>What the booking screens need to pick a doctor.</summary>
public record DoctorSummary(int Id, string FullName, string Specialty, short DefaultSlotMinutes);
