using System.ComponentModel.DataAnnotations;
using Hms.Api.Common;
using Hms.Api.Core;
using Hms.Api.Data;
using Hms.Api.Opd;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Hms.Api.Ipd;

public record RequestAdmissionRequest(long PatientId, [StringLength(500)] string? Reason);
public record BedRequest(int BedId);
public record DischargeRequest([Required, StringLength(4000)] string Summary);

public record CurrentBedDto(int BedId, string BedNo, string WardName, DateTime Since);
public record AdmissionDto(
    long Id, long PatientId, string PatientName, string Mrn, int AdmittingDoctorId, string DoctorName, AdmissionStatus Status,
    DateTime RequestedAt, DateTime? AdmittedAt, DateTime? DischargedAt, string? Reason, string? DischargeSummary,
    CurrentBedDto? Bed, byte[] RowVersion);

// Roles are set per action; stacked [Authorize] attributes would all have to pass.
[ApiController, Route("api/admissions")]
public class AdmissionsController(HmsDbContext db, CurrentDoctor currentDoctor, ICurrentUser current, TimeProvider clock) : ControllerBase
{
    /// <summary>Requested and admitted patients, newest request first.</summary>
    [HttpGet, Authorize(Roles = Roles.IpdRead)]
    public async Task<AdmissionDto[]> Active(AdmissionStatus? status, CancellationToken ct)
    {
        var statuses = status is { } s ? [s] : new[] { AdmissionStatus.Requested, AdmissionStatus.Admitted };
        var rows = await Project(db.Admissions.AsNoTracking().Where(a => statuses.Contains(a.Status))).ToListAsync(ct);
        return [.. rows.OrderByDescending(a => a.RequestedAt)];
    }

    [HttpGet("{id:long}"), Authorize(Roles = Roles.IpdRead)]
    public async Task<ActionResult<AdmissionDto>> Get(long id, CancellationToken ct) =>
        await Project(db.Admissions.AsNoTracking().Where(a => a.Id == id)).SingleOrDefaultAsync(ct) is { } dto ? dto : NotFound();

    /// <summary>A doctor asks for the patient to be admitted. Nothing is reserved until a bed is assigned.</summary>
    [HttpPost, Authorize(Roles = Roles.Doctor)]
    public async Task<ActionResult<AdmissionDto>> RequestAdmission(RequestAdmissionRequest req, CancellationToken ct)
    {
        var doctor = await currentDoctor.IdAsync(ct);
        if (doctor is null) return Problem("Only doctors can request an admission.", statusCode: StatusCodes.Status403Forbidden);
        if (!await db.Patients.AnyAsync(p => p.Id == req.PatientId, ct)) return Problem("Patient not found.", statusCode: StatusCodes.Status400BadRequest);

        var branchId = await db.Doctors.Where(d => d.Id == doctor).Select(d => d.Staff.BranchId).SingleAsync(ct);
        var admission = new Admission
        {
            BranchId = branchId, PatientId = req.PatientId, AdmittingDoctorId = doctor.Value,
            AdmissionReason = req.Reason?.Trim(), RequestedAt = clock.GetUtcNow().UtcDateTime, CreatedBy = current.UserId,
        };
        db.Admissions.Add(admission);
        if (await TrySave(ct) is { } conflict) return conflict;
        return CreatedAtAction(nameof(Get), new { id = admission.Id }, await Reload(admission.Id, ct));
    }

    [HttpPost("{id:long}/admit"), Authorize(Roles = Roles.IpdAdmit)]
    public Task<ActionResult<AdmissionDto>> Admit(long id, BedRequest req, CancellationToken ct) =>
        Change(id, req.BedId, (a, bed, _) => a.Admit(bed!, clock.GetUtcNow().UtcDateTime), ct);

    [HttpPost("{id:long}/transfer"), Authorize(Roles = Roles.IpdBeds)]
    public Task<ActionResult<AdmissionDto>> Transfer(long id, BedRequest req, CancellationToken ct) =>
        Change(id, req.BedId, (a, bed, current) => a.Transfer(bed!, current!, clock.GetUtcNow().UtcDateTime), ct);

    [HttpPost("{id:long}/discharge"), Authorize(Roles = Roles.Doctor + "," + Roles.Admin)]
    public Task<ActionResult<AdmissionDto>> Discharge(long id, DischargeRequest req, CancellationToken ct) =>
        Change(id, null, (a, _, current) => a.Discharge(current!, req.Summary, clock.GetUtcNow().UtcDateTime), ct);

    [HttpPost("{id:long}/cancel"), Authorize(Roles = Roles.Doctor + "," + Roles.Admin)]
    public Task<ActionResult<AdmissionDto>> Cancel(long id, CancellationToken ct) =>
        Change(id, null, (a, _, _) => a.Cancel(), ct);

    /// <summary>
    /// Loads the admission, the bed it is moving to (if any) and the bed it is in now, applies the change in the
    /// domain model, and saves. The unique indexes on open assignments decide any race for the same bed.
    /// </summary>
    private async Task<ActionResult<AdmissionDto>> Change(long id, int? bedId, Action<Admission, Bed?, Bed?> change, CancellationToken ct)
    {
        var admission = await db.Admissions.Include(a => a.Assignments).SingleOrDefaultAsync(a => a.Id == id, ct);
        if (admission is null) return NotFound();

        Bed? target = null;
        if (bedId is { } wanted)
        {
            target = await db.Beds.SingleOrDefaultAsync(b => b.Id == wanted, ct);
            if (target is null) return Problem("Bed not found.", statusCode: StatusCodes.Status400BadRequest);
        }
        var open = admission.CurrentAssignment;
        var currentBed = open is null ? null : await db.Beds.SingleAsync(b => b.Id == open.BedId, ct);

        change(admission, target, currentBed);
        if (await TrySave(ct) is { } conflict) return conflict;
        return await Reload(id, ct);
    }

    private async Task<ActionResult?> TrySave(CancellationToken ct)
    {
        try { await db.SaveChangesAsync(ct); return null; }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation())
        {
            return Problem("That bed was just taken, or the patient already has an open admission.", statusCode: StatusCodes.Status409Conflict);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Problem("The admission or bed changed meanwhile. Reload and try again.", statusCode: StatusCodes.Status409Conflict);
        }
    }

    private async Task<AdmissionDto> Reload(long id, CancellationToken ct) =>
        await Project(db.Admissions.AsNoTracking().Where(a => a.Id == id)).SingleAsync(ct);

    private IQueryable<AdmissionDto> Project(IQueryable<Admission> query) =>
        from a in query
        join p in db.Patients on a.PatientId equals p.Id
        join d in db.Doctors on a.AdmittingDoctorId equals d.Id
        select new AdmissionDto(a.Id, a.PatientId, p.FirstName + " " + p.LastName, p.Mrn, a.AdmittingDoctorId, d.Staff.FullName,
            a.Status, a.RequestedAt, a.AdmittedAt, a.DischargedAt, a.AdmissionReason, a.DischargeSummary,
            a.Assignments.Where(x => x.ToAt == null)
                .Select(x => new CurrentBedDto(x.BedId, x.Bed.BedNo, db.Wards.Where(w => w.Id == x.Bed.WardId).Select(w => w.Name).First(), x.FromAt))
                .FirstOrDefault(),
            a.RowVersion);
}
