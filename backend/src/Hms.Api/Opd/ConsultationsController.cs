using Hms.Api.Common;
using Hms.Api.Core;
using Hms.Api.Data;
using Hms.Api.Patients;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Hms.Api.Opd;

// Roles are set per action; the treating doctor owns writes.
[ApiController, Route("api/consultations")]
public class ConsultationsController(HmsDbContext db, CurrentDoctor currentDoctor, ICurrentUser current, TimeProvider clock) : ControllerBase
{
    /// <summary>Starts the consultation for a checked-in appointment, or returns the one already started.</summary>
    [HttpPost, Authorize(Roles = Roles.Doctor)]
    public async Task<ActionResult<ConsultationDto>> Start(StartConsultationRequest req, CancellationToken ct)
    {
        var appointment = await db.Appointments.SingleOrDefaultAsync(a => a.Id == req.AppointmentId, ct);
        if (appointment is null) return NotFound();
        if (appointment.DoctorId != await currentDoctor.IdAsync(ct)) return Forbid();

        var existing = await db.Consultations.AsNoTracking().SingleOrDefaultAsync(c => c.AppointmentId == appointment.Id, ct);
        if (existing is not null) return await Load(existing.Id, ct);

        appointment.StartConsultation();
        var consultation = new Consultation
        {
            BranchId = appointment.BranchId, PatientId = appointment.PatientId, DoctorId = appointment.DoctorId,
            AppointmentId = appointment.Id, ConsultedAt = clock.GetUtcNow().UtcDateTime, CreatedBy = current.UserId,
            Complaint = appointment.Reason,
        };
        db.Consultations.Add(consultation);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation()) { return await Load((await db.Consultations.AsNoTracking().SingleAsync(c => c.AppointmentId == appointment.Id, ct)).Id, ct); }
        catch (DbUpdateConcurrencyException) { return Conflict(); }
        return CreatedAtAction(nameof(Get), new { id = consultation.Id }, (await Load(consultation.Id, ct)).Value);
    }

    [HttpGet("{id:long}"), Authorize(Roles = Roles.ClinicalRead)]
    public async Task<ActionResult<ConsultationDto>> Get(long id, CancellationToken ct)
    {
        var dto = await Load(id, ct);
        if (dto.Value is null) return dto;
        db.Audit(AuditAction.View, nameof(Consultation), id);
        await db.SaveChangesAsync(ct);
        return dto;
    }

    /// <summary>Saves the whole draft: findings, vitals and the prescription (replaced as a set).</summary>
    [HttpPut("{id:long}"), Authorize(Roles = Roles.Doctor)]
    public async Task<ActionResult<ConsultationDto>> Update(long id, UpdateConsultationRequest req, CancellationToken ct)
    {
        var consultation = await Own(id, ct);
        if (consultation is null) return NotFound();
        if (consultation.DoctorId != await currentDoctor.IdAsync(ct)) return Forbid();
        consultation.EnsureEditable();

        if (req.Consultation.Prescription is { } rx && await UnknownMedicine(rx, ct) is { } bad)
            return Problem($"Medicine {bad} is not in the active catalog.", statusCode: StatusCodes.Status400BadRequest);

        Apply(consultation, req.Consultation);
        db.Entry(consultation).Property(c => c.RowVersion).OriginalValue = req.RowVersion;
        // Prescription-only edits leave the consultation row untouched; mark it so the version check still runs.
        db.Entry(consultation).Property(c => c.Notes).IsModified = true;
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException)
        {
            return Problem("This consultation was changed elsewhere. Reload and try again.", statusCode: StatusCodes.Status409Conflict);
        }
        return await Load(id, ct);
    }

    /// <summary>Finishes the visit: the record becomes read-only and the appointment is completed.</summary>
    [HttpPost("{id:long}/complete"), Authorize(Roles = Roles.Doctor)]
    public async Task<ActionResult<ConsultationDto>> Complete(long id, CancellationToken ct)
    {
        var consultation = await Own(id, ct);
        if (consultation is null) return NotFound();
        if (consultation.DoctorId != await currentDoctor.IdAsync(ct)) return Forbid();

        consultation.Complete(clock.GetUtcNow().UtcDateTime);
        if (consultation.AppointmentId is { } appointmentId)
            (await db.Appointments.SingleAsync(a => a.Id == appointmentId, ct)).Complete();
        await db.SaveChangesAsync(ct);
        return await Load(id, ct);
    }

    private Task<Consultation?> Own(long id, CancellationToken ct) =>
        db.Consultations.Include(c => c.Prescription).SingleOrDefaultAsync(c => c.Id == id, ct);

    private async Task<int?> UnknownMedicine(PrescriptionInput rx, CancellationToken ct)
    {
        var ids = rx.Items.Select(i => i.MedicineId).Distinct().ToList();
        var known = await db.Medicines.Where(m => ids.Contains(m.Id) && m.IsActive).Select(m => m.Id).ToListAsync(ct);
        return ids.Cast<int?>().FirstOrDefault(id => !known.Contains(id!.Value));
    }

    private static void Apply(Consultation c, ConsultationInput i)
    {
        c.Complaint = Blank(i.Complaint);
        c.BpSystolic = i.BpSystolic; c.BpDiastolic = i.BpDiastolic; c.PulseBpm = i.PulseBpm;
        c.TemperatureC = i.TemperatureC; c.Spo2Percent = i.Spo2Percent; c.WeightKg = i.WeightKg; c.HeightCm = i.HeightCm;
        c.Diagnosis = Blank(i.Diagnosis);
        c.IcdCode = Blank(i.IcdCode);
        c.Notes = Blank(i.Notes);

        if (i.Prescription is null || i.Prescription.Items.Count == 0) { c.Prescription = null; return; }
        c.Prescription = new Prescription
        {
            IssuedAt = c.Prescription?.IssuedAt ?? DateTime.UtcNow,
            Advice = Blank(i.Prescription.Advice),
            Items = [.. i.Prescription.Items.Select(x => new PrescriptionItem
            {
                MedicineId = x.MedicineId, Dosage = x.Dosage.Trim(), Frequency = x.Frequency.Trim(),
                DurationDays = x.DurationDays, Instructions = Blank(x.Instructions),
            })],
        };
    }

    private async Task<ActionResult<ConsultationDto>> Load(long id, CancellationToken ct)
    {
        var c = await db.Consultations.AsNoTracking().Include(x => x.Prescription).SingleOrDefaultAsync(x => x.Id == id, ct);
        if (c is null) return NotFound();
        var patient = await db.Patients.AsNoTracking().SingleAsync(p => p.Id == c.PatientId, ct);
        var medicineIds = c.Prescription?.Items.Select(i => i.MedicineId).ToList() ?? [];
        var names = await db.Medicines.Where(m => medicineIds.Contains(m.Id))
            .ToDictionaryAsync(m => m.Id, m => m.Name + (m.Strength == null ? "" : " " + m.Strength), ct);

        return new ConsultationDto(
            c.Id, c.AppointmentId,
            new ConsultationPatientDto(patient.Id, patient.Mrn, patient.FirstName + " " + patient.LastName, patient.DateOfBirth,
                patient.Gender, patient.BloodGroup, [.. patient.Allergies.Select(a => new AllergyDto(a.Allergen, a.Reaction, a.Severity))]),
            c.DoctorId, c.ConsultedAt, c.CompletedAt,
            new ConsultationInput(c.Complaint, c.BpSystolic, c.BpDiastolic, c.PulseBpm, c.TemperatureC, c.Spo2Percent,
                c.WeightKg, c.HeightCm, c.Diagnosis, c.IcdCode, c.Notes, null),
            c.Prescription is null ? null : new PrescriptionDto(c.Prescription.Advice, [.. c.Prescription.Items.Select(i =>
                new PrescriptionItemDto(i.MedicineId, names.GetValueOrDefault(i.MedicineId, "?"), i.Dosage, i.Frequency, i.DurationDays, i.Instructions))]),
            c.RowVersion);
    }

    private static string? Blank(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
}
