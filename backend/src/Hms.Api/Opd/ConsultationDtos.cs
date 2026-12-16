using System.ComponentModel.DataAnnotations;
using Hms.Api.Patients;

namespace Hms.Api.Opd;

public record StartConsultationRequest(long AppointmentId);

public record PrescriptionItemInput(
    int MedicineId,
    [Required, StringLength(50)] string Dosage,
    [Required, StringLength(50)] string Frequency,
    [Range(1, 365)] short DurationDays,
    [StringLength(200)] string? Instructions);

public record PrescriptionInput([StringLength(1000)] string? Advice, [Required] List<PrescriptionItemInput> Items);

public record ConsultationInput(
    [StringLength(1000)] string? Complaint,
    [Range(50, 300)] short? BpSystolic,
    [Range(30, 200)] short? BpDiastolic,
    [Range(20, 300)] short? PulseBpm,
    [Range(25, 45)] decimal? TemperatureC,
    [Range(0, 100)] byte? Spo2Percent,
    [Range(0.5, 500)] decimal? WeightKg,
    [Range(20, 260)] decimal? HeightCm,
    [StringLength(1000)] string? Diagnosis,
    [StringLength(10)] string? IcdCode,
    string? Notes,
    PrescriptionInput? Prescription);

public record UpdateConsultationRequest(ConsultationInput Consultation, [Required] byte[] RowVersion);

public record PrescriptionItemDto(int MedicineId, string MedicineName, string Dosage, string Frequency, short DurationDays, string? Instructions);
public record PrescriptionDto(string? Advice, List<PrescriptionItemDto> Items);

/// <summary>What the doctor needs about the patient while consulting, allergies first.</summary>
public record ConsultationPatientDto(long Id, string Mrn, string FullName, DateOnly DateOfBirth, Gender Gender, string? BloodGroup, List<AllergyDto> Allergies);

public record ConsultationDto(
    long Id, long? AppointmentId, ConsultationPatientDto Patient, int DoctorId, DateTime ConsultedAt, DateTime? CompletedAt,
    ConsultationInput Consultation, PrescriptionDto? Prescription, byte[] RowVersion);

public record MedicineDto(int Id, string Name, string? GenericName, string? Form, string? Strength, bool IsActive);
public record MedicineInput(
    [Required, StringLength(150)] string Name, [StringLength(150)] string? GenericName,
    [StringLength(30)] string? Form, [StringLength(30)] string? Strength, bool IsActive = true);
