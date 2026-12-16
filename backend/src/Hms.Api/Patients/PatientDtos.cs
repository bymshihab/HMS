using System.ComponentModel.DataAnnotations;

namespace Hms.Api.Patients;

public record EmergencyContactDto(
    [Required, StringLength(150)] string Name,
    [Required, StringLength(50)] string Relationship,
    [Required, StringLength(30)] string Phone);

public record AllergyDto(
    [Required, StringLength(150)] string Allergen,
    [StringLength(200)] string? Reaction,
    AllergySeverity Severity);

/// <summary>Demographics shared by register and update.</summary>
public record PatientInput(
    [Required, StringLength(100)] string FirstName,
    [Required, StringLength(100)] string LastName,
    DateOnly DateOfBirth,
    Gender Gender,
    [Required, StringLength(30)] string Phone,
    [EmailAddress, StringLength(200)] string? Email,
    [StringLength(300)] string? Address,
    [StringLength(30)] string? NationalId,
    [RegularExpression(@"^(A|B|AB|O)[+-]$", ErrorMessage = "Blood group must be A+, A-, B+, B-, AB+, AB-, O+ or O-.")]
    string? BloodGroup,
    List<EmergencyContactDto>? EmergencyContacts,
    List<AllergyDto>? Allergies);

/// <summary>Register request. A second submission with ConfirmNotDuplicate = true overrides the duplicate warning.</summary>
public record RegisterPatientRequest(PatientInput Patient, bool ConfirmNotDuplicate = false);

public record UpdatePatientRequest(PatientInput Patient, [Required] byte[] RowVersion);

public record PatientSummary(long Id, string Mrn, string FirstName, string LastName, DateOnly DateOfBirth, Gender Gender, string Phone);

public record PatientDetail(
    long Id, string Mrn, string FirstName, string LastName, DateOnly DateOfBirth, Gender Gender, string Phone,
    string? Email, string? Address, string? NationalId, string? BloodGroup, int RegisteredBranchId,
    List<EmergencyContactDto> EmergencyContacts, List<AllergyDto> Allergies, byte[] RowVersion);

public record PagedResult<T>(List<T> Items, int Total);

public record DuplicateWarning(string Title, List<PatientSummary> Candidates);
