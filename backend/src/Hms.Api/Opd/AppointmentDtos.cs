using System.ComponentModel.DataAnnotations;

namespace Hms.Api.Opd;

public record BookAppointmentRequest(long PatientId, int DoctorId, DateTime StartAt, [StringLength(300)] string? Reason);
public record RescheduleRequest(DateTime StartAt, [Required] byte[] RowVersion);
public record CancelRequest([Required, StringLength(300)] string Reason);

public record SlotDto(DateTime StartAt, DateTime EndAt, bool IsFree);

public record AppointmentDto(
    long Id, long PatientId, string PatientName, string Mrn, int DoctorId, string DoctorName,
    DateTime StartAt, DateTime EndAt, AppointmentStatus Status, string? Reason, string? CancelReason, byte[] RowVersion);
