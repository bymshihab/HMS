using Hms.Api.Common;
using Hms.Api.Core;
using Hms.Api.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Hms.Api.Patients;

[ApiController, Route("api/patients"), Authorize(Roles = Roles.PatientRead)]
public class PatientsController(HmsDbContext db, ICurrentUser current) : ControllerBase
{
    private const int MaxPageSize = 100;

    /// <summary>Search by MRN, phone, or name prefix. Every space-separated term must match one of them.</summary>
    [HttpGet]
    public async Task<PagedResult<PatientSummary>> Search(string? q, int page = 1, int pageSize = 20, CancellationToken ct = default)
    {
        pageSize = Math.Clamp(pageSize, 1, MaxPageSize);
        page = Math.Max(page, 1);

        var query = db.Patients.AsNoTracking();
        foreach (var term in (q ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var t = term;
            var mrn = t.StartsWith("MRN", StringComparison.OrdinalIgnoreCase) ? t.ToUpperInvariant() : "MRN" + t;
            query = query.Where(p => p.Mrn == mrn || p.Phone.StartsWith(t) || p.FirstName.StartsWith(t) || p.LastName.StartsWith(t));
        }

        var total = await query.CountAsync(ct);
        var items = await query.OrderBy(p => p.LastName).ThenBy(p => p.FirstName).ThenBy(p => p.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(p => new PatientSummary(p.Id, p.Mrn, p.FirstName, p.LastName, p.DateOfBirth, p.Gender, p.Phone))
            .ToListAsync(ct);
        return new PagedResult<PatientSummary>(items, total);
    }

    [HttpGet("{id:long}")]
    public async Task<ActionResult<PatientDetail>> Get(long id, CancellationToken ct)
    {
        var patient = await db.Patients.AsNoTracking().SingleOrDefaultAsync(p => p.Id == id, ct);
        if (patient is null) return NotFound();

        db.Audit(AuditAction.View, nameof(Patient), id); // FR-4: who viewed patient data
        await db.SaveChangesAsync(ct);
        return ToDetail(patient);
    }

    [HttpPost, Authorize(Roles = Roles.PatientWrite)]
    public async Task<ActionResult<PatientDetail>> Register(RegisterPatientRequest req, CancellationToken ct)
    {
        if (DateOfBirthError(req.Patient) is { } error) return error;

        if (!req.ConfirmNotDuplicate)
        {
            var candidates = await FindLikelyDuplicates(req.Patient, ct);
            if (candidates.Count > 0)
                return Conflict(new DuplicateWarning(
                    "A patient with the same details already exists. Resubmit with confirmNotDuplicate to register anyway.",
                    candidates));
        }

        var patient = new Patient { RegisteredBranchId = current.BranchId!.Value };
        Apply(patient, req.Patient);
        db.Patients.Add(patient);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation()) { return NationalIdTaken(); }

        return CreatedAtAction(nameof(Get), new { id = patient.Id }, ToDetail(patient));
    }

    [HttpPut("{id:long}"), Authorize(Roles = Roles.PatientWrite)]
    public async Task<ActionResult<PatientDetail>> Update(long id, UpdatePatientRequest req, CancellationToken ct)
    {
        if (DateOfBirthError(req.Patient) is { } error) return error;

        var patient = await db.Patients.SingleOrDefaultAsync(p => p.Id == id, ct);
        if (patient is null) return NotFound();

        Apply(patient, req.Patient);
        db.Entry(patient).Property(p => p.RowVersion).OriginalValue = req.RowVersion;
        // Child lists may change without any patient column changing; force the stamp and the version check.
        db.Entry(patient).Property(p => p.UpdatedAt).IsModified = true;
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException)
        {
            return Problem("This patient was changed by someone else. Reload and try again.", statusCode: StatusCodes.Status409Conflict);
        }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation()) { return NationalIdTaken(); }

        return ToDetail(patient);
    }

    /// <summary>Soft delete only; patient records are never physically removed.</summary>
    [HttpDelete("{id:long}"), Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Delete(long id, CancellationToken ct)
    {
        var patient = await db.Patients.SingleOrDefaultAsync(p => p.Id == id, ct);
        if (patient is null) return NotFound();
        patient.IsDeleted = true;
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    private async Task<List<PatientSummary>> FindLikelyDuplicates(PatientInput i, CancellationToken ct)
    {
        var first = i.FirstName.Trim();
        var last = i.LastName.Trim();
        var phone = i.Phone.Trim();
        return await db.Patients.AsNoTracking()
            .Where(p => p.DateOfBirth == i.DateOfBirth && (p.Phone == phone || (p.FirstName == first && p.LastName == last)))
            .Take(5)
            .Select(p => new PatientSummary(p.Id, p.Mrn, p.FirstName, p.LastName, p.DateOfBirth, p.Gender, p.Phone))
            .ToListAsync(ct);
    }

    private ActionResult? DateOfBirthError(PatientInput i) =>
        i.DateOfBirth > DateOnly.FromDateTime(DateTime.UtcNow) || i.DateOfBirth.Year < 1900
            ? ValidationProblem(new ValidationProblemDetails { Errors = { ["patient.dateOfBirth"] = ["Date of birth is not valid."] } })
            : null;

    private ActionResult NationalIdTaken() =>
        Problem("Another patient is already registered with this national ID.", statusCode: StatusCodes.Status409Conflict);

    /// <summary>Copies the input onto the entity; the two child lists are replaced as a set.</summary>
    private static void Apply(Patient p, PatientInput i)
    {
        p.FirstName = i.FirstName.Trim();
        p.LastName = i.LastName.Trim();
        p.DateOfBirth = i.DateOfBirth;
        p.Gender = i.Gender;
        p.Phone = i.Phone.Trim();
        p.Email = Blank(i.Email);
        p.Address = Blank(i.Address);
        p.NationalId = Blank(i.NationalId);
        p.BloodGroup = Blank(i.BloodGroup);

        p.EmergencyContacts.Clear();
        p.EmergencyContacts.AddRange((i.EmergencyContacts ?? []).Select(c =>
            new EmergencyContact { Name = c.Name.Trim(), Relationship = c.Relationship.Trim(), Phone = c.Phone.Trim() }));
        p.Allergies.Clear();
        p.Allergies.AddRange((i.Allergies ?? []).Select(a =>
            new Allergy { Allergen = a.Allergen.Trim(), Reaction = Blank(a.Reaction), Severity = a.Severity }));
    }

    private static string? Blank(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    private static PatientDetail ToDetail(Patient p) => new(
        p.Id, p.Mrn, p.FirstName, p.LastName, p.DateOfBirth, p.Gender, p.Phone, p.Email, p.Address, p.NationalId,
        p.BloodGroup, p.RegisteredBranchId,
        [.. p.EmergencyContacts.Select(c => new EmergencyContactDto(c.Name, c.Relationship, c.Phone))],
        [.. p.Allergies.Select(a => new AllergyDto(a.Allergen, a.Reaction, a.Severity))],
        p.RowVersion);
}
