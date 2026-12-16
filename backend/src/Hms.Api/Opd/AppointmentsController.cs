using Hms.Api.Common;
using Hms.Api.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Hms.Api.Opd;

// Roles are set per action: stacked [Authorize] attributes require ALL of them, so no class-level role here.
[ApiController, Route("api/appointments")]
public class AppointmentsController(HmsDbContext db, CurrentDoctor currentDoctor, TimeProvider clock) : ControllerBase
{
    private static readonly AppointmentStatus[] Live = [AppointmentStatus.Cancelled, AppointmentStatus.NoShow];

    /// <summary>The doctor's slots for a day. The database index, not this list, is what prevents double booking.</summary>
    [HttpGet("slots"), Authorize(Roles = Roles.Scheduling)]
    public async Task<ActionResult<SlotDto[]>> Slots(int doctorId, DateOnly date, CancellationToken ct)
    {
        if (!await db.Doctors.AnyAsync(d => d.Id == doctorId, ct)) return NotFound();
        var slots = await SlotsOf(doctorId, date, ct);
        var from = date.ToDateTime(TimeOnly.MinValue);
        var taken = await db.Appointments.Where(a => a.DoctorId == doctorId && a.StartAt >= from && a.StartAt < from.AddDays(1)
                && !Live.Contains(a.Status)).Select(a => a.StartAt).ToListAsync(ct);
        return slots.Select(s => new SlotDto(s.Start, s.End, !taken.Contains(s.Start))).ToArray();
    }

    /// <summary>One doctor's appointments for a day, in time order. Doctors only ever see their own queue.</summary>
    [HttpGet("queue"), Authorize(Roles = Roles.DoctorLookup)]
    public async Task<ActionResult<AppointmentDto[]>> Queue(int? doctorId, DateOnly date, CancellationToken ct)
    {
        if (await currentDoctor.IdAsync(ct) is { } own && User.IsInRole(Roles.Doctor) && !User.IsInRole(Roles.Admin))
            doctorId = own;
        if (doctorId is null) return Problem("doctorId is required.", statusCode: StatusCodes.Status400BadRequest);

        var from = date.ToDateTime(TimeOnly.MinValue);
        var day = await Project(db.Appointments.AsNoTracking()
            .Where(a => a.DoctorId == doctorId && a.StartAt >= from && a.StartAt < from.AddDays(1))).ToListAsync(ct);
        return day.OrderBy(a => a.StartAt).ToArray(); // one doctor-day is small; sorting after the projection keeps the SQL simple
    }

    [HttpGet("{id:long}"), Authorize(Roles = Roles.DoctorLookup)]
    public async Task<ActionResult<AppointmentDto>> Get(long id, CancellationToken ct) =>
        await Project(db.Appointments.AsNoTracking().Where(a => a.Id == id)).SingleOrDefaultAsync(ct) is { } dto
            ? dto : NotFound();

    [HttpPost, Authorize(Roles = Roles.Scheduling)]
    public async Task<ActionResult<AppointmentDto>> Book(BookAppointmentRequest req, CancellationToken ct)
    {
        var doctor = await db.Doctors.Include(d => d.Staff).SingleOrDefaultAsync(d => d.Id == req.DoctorId && d.Staff.IsActive, ct);
        if (doctor is null) return Problem("Doctor not found.", statusCode: StatusCodes.Status400BadRequest);
        if (!await db.Patients.AnyAsync(p => p.Id == req.PatientId, ct)) return Problem("Patient not found.", statusCode: StatusCodes.Status400BadRequest);
        if (await SlotError(req.DoctorId, req.StartAt, ct) is var (error, end) && error is not null) return Bad(error);

        var appointment = new Appointment
        {
            BranchId = doctor.Staff.BranchId, PatientId = req.PatientId, DoctorId = req.DoctorId,
            StartAt = req.StartAt, EndAt = end, Reason = req.Reason?.Trim(),
        };
        db.Appointments.Add(appointment);
        if (await TrySave(ct) is { } conflict) return conflict;
        return CreatedAtAction(nameof(Get), new { id = appointment.Id }, await Project(db.Appointments.Where(a => a.Id == appointment.Id)).SingleAsync(ct));
    }

    [HttpPut("{id:long}/reschedule"), Authorize(Roles = Roles.Scheduling)]
    public async Task<ActionResult<AppointmentDto>> Reschedule(long id, RescheduleRequest req, CancellationToken ct)
    {
        var appointment = await db.Appointments.SingleOrDefaultAsync(a => a.Id == id, ct);
        if (appointment is null) return NotFound();
        if (await SlotError(appointment.DoctorId, req.StartAt, ct) is var (error, end) && error is not null) return Bad(error);

        appointment.Reschedule(req.StartAt, end);
        db.Entry(appointment).Property(a => a.RowVersion).OriginalValue = req.RowVersion;
        if (await TrySave(ct) is { } conflict) return conflict;
        return await Project(db.Appointments.Where(a => a.Id == id)).SingleAsync(ct);
    }

    [HttpPost("{id:long}/cancel"), Authorize(Roles = Roles.Scheduling)]
    public Task<ActionResult<AppointmentDto>> Cancel(long id, CancelRequest req, CancellationToken ct) =>
        Transition(id, a => a.Cancel(req.Reason.Trim()), ct);

    [HttpPost("{id:long}/check-in"), Authorize(Roles = Roles.Scheduling)]
    public Task<ActionResult<AppointmentDto>> CheckIn(long id, CancellationToken ct) => Transition(id, a => a.CheckIn(), ct);

    [HttpPost("{id:long}/no-show"), Authorize(Roles = Roles.Scheduling)]
    public Task<ActionResult<AppointmentDto>> NoShow(long id, CancellationToken ct) => Transition(id, a => a.MarkNoShow(), ct);

    private async Task<ActionResult<AppointmentDto>> Transition(long id, Action<Appointment> change, CancellationToken ct)
    {
        var appointment = await db.Appointments.SingleOrDefaultAsync(a => a.Id == id, ct);
        if (appointment is null) return NotFound();
        change(appointment);
        if (await TrySave(ct) is { } conflict) return conflict;
        return await Project(db.Appointments.Where(a => a.Id == id)).SingleAsync(ct);
    }

    /// <summary>Checks the start is a future slot of the doctor's schedule; returns the slot end when it is.</summary>
    private async Task<(string? Error, DateTime End)> SlotError(int doctorId, DateTime startAt, CancellationToken ct)
    {
        if (startAt <= clock.GetLocalNow().DateTime) return ("Appointments must be in the future.", default);
        var slot = (await SlotsOf(doctorId, DateOnly.FromDateTime(startAt), ct)).FirstOrDefault(s => s.Start == startAt);
        return slot == default
            ? ("That time is not a bookable slot in the doctor's schedule.", default)
            : (null, slot.End);
    }

    /// <summary>Every slot the doctor's schedule defines on that date.</summary>
    private async Task<List<(DateTime Start, DateTime End)>> SlotsOf(int doctorId, DateOnly date, CancellationToken ct)
    {
        var windows = await db.DoctorSchedules.AsNoTracking()
            .Where(s => s.DoctorId == doctorId && s.IsActive && s.DayOfWeek == date.DayOfWeek).ToListAsync(ct);
        var slots = new List<(DateTime, DateTime)>();
        foreach (var w in windows)
            for (var t = w.StartTime; t.AddMinutes(w.SlotMinutes) <= w.EndTime && t.AddMinutes(w.SlotMinutes) > t; t = t.AddMinutes(w.SlotMinutes))
                slots.Add((date.ToDateTime(t), date.ToDateTime(t.AddMinutes(w.SlotMinutes))));
        return [.. slots.OrderBy(s => s.Item1)];
    }

    /// <summary>Saves; a taken slot (unique index) or a stale row version becomes a 409.</summary>
    private async Task<ActionResult?> TrySave(CancellationToken ct)
    {
        try { await db.SaveChangesAsync(ct); return null; }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation())
        {
            return Problem("That slot was just taken. Pick another time.", statusCode: StatusCodes.Status409Conflict);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Problem("This appointment was changed by someone else. Reload and try again.", statusCode: StatusCodes.Status409Conflict);
        }
    }

    private ActionResult Bad(string message) => Problem(message, statusCode: StatusCodes.Status400BadRequest);

    private IQueryable<AppointmentDto> Project(IQueryable<Appointment> query) =>
        from a in query
        join p in db.Patients on a.PatientId equals p.Id
        join d in db.Doctors on a.DoctorId equals d.Id
        select new AppointmentDto(a.Id, a.PatientId, p.FirstName + " " + p.LastName, p.Mrn, a.DoctorId, d.Staff.FullName,
            a.StartAt, a.EndAt, a.Status, a.Reason, a.CancelReason, a.RowVersion);
}
