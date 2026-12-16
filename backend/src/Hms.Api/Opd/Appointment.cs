using Hms.Api.Common;

namespace Hms.Api.Opd;

public enum AppointmentStatus { Booked, CheckedIn, InConsultation, Completed, Cancelled, NoShow }

/// <summary>Times are hospital wall-clock time without an offset, like the doctor schedules.</summary>
public class Appointment : IAudited, IStamped, IBranchOwned
{
    public long Id { get; set; }
    public int BranchId { get; set; }
    public long PatientId { get; set; }
    public int DoctorId { get; set; }
    public DateTime StartAt { get; set; }
    public DateTime EndAt { get; set; }
    public AppointmentStatus Status { get; private set; } = AppointmentStatus.Booked;
    public string? Reason { get; set; }
    public string? CancelReason { get; private set; }
    public DateTime CreatedAt { get; set; }
    public Guid? CreatedBy { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public Guid? UpdatedBy { get; set; }
    public byte[] RowVersion { get; set; } = [];

    // Booked -> CheckedIn -> InConsultation -> Completed; Booked/CheckedIn -> Cancelled; Booked -> NoShow.
    public void CheckIn() => Move(AppointmentStatus.CheckedIn, AppointmentStatus.Booked);
    public void StartConsultation() => Move(AppointmentStatus.InConsultation, AppointmentStatus.CheckedIn);
    public void Complete() => Move(AppointmentStatus.Completed, AppointmentStatus.InConsultation);
    public void MarkNoShow() => Move(AppointmentStatus.NoShow, AppointmentStatus.Booked);

    public void Cancel(string reason)
    {
        Move(AppointmentStatus.Cancelled, AppointmentStatus.Booked, AppointmentStatus.CheckedIn);
        CancelReason = reason;
    }

    public void Reschedule(DateTime startAt, DateTime endAt)
    {
        if (Status != AppointmentStatus.Booked)
            throw new InvalidTransitionException($"A {Status} appointment cannot be rescheduled.");
        StartAt = startAt;
        EndAt = endAt;
    }

    private void Move(AppointmentStatus to, params AppointmentStatus[] allowedFrom)
    {
        if (!allowedFrom.Contains(Status))
            throw new InvalidTransitionException($"An appointment that is {Status} cannot become {to}.");
        Status = to;
    }
}
