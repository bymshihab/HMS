using Hms.Api.Common;
using Hms.Api.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Hms.Api.Core;

[ApiController, Route("api/staff"), Authorize(Roles = Roles.Admin)]
public class StaffController(HmsDbContext db, UserManager<AppUser> users, ICurrentUser current) : ControllerBase
{
    [HttpGet]
    public async Task<StaffDto[]> List(StaffType? type, CancellationToken ct)
    {
        var staff = await db.Staff.AsNoTracking().Include(s => s.Doctor)
            .Where(s => type == null || s.StaffType == type)
            .OrderBy(s => s.FullName).ToListAsync(ct);
        return [.. staff.Select(ToDto)];
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<StaffDto>> Get(int id, CancellationToken ct)
    {
        var staff = await db.Staff.AsNoTracking().Include(s => s.Doctor).SingleOrDefaultAsync(s => s.Id == id, ct);
        return staff is null ? NotFound() : ToDto(staff);
    }

    [HttpPost]
    public async Task<ActionResult<StaffDto>> Create(CreateStaffRequest req, CancellationToken ct)
    {
        if (Validate(req.Staff) is { } invalid) return invalid;
        if (req.Login is not null && RoleFor(req.Staff.StaffType) is null)
            return Problem("This staff type cannot have a login.", statusCode: StatusCodes.Status400BadRequest);
        if (await DepartmentMissing(req.Staff.DepartmentId, ct)) return DepartmentNotFound();

        var staff = new Staff { BranchId = current.BranchId!.Value };
        Apply(staff, req.Staff);

        // The user and the staff record are created together or not at all.
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (req.Login is not null)
        {
            var user = new AppUser { UserName = req.Login.Email, Email = req.Login.Email, EmailConfirmed = true, FullName = staff.FullName };
            var created = await users.CreateAsync(user, req.Login.Password);
            if (!created.Succeeded) return IdentityProblem(created);
            await users.AddToRoleAsync(user, RoleFor(staff.StaffType)!);
            db.UserBranches.Add(new UserBranch { UserId = user.Id, BranchId = staff.BranchId, IsDefault = true });
            staff.UserId = user.Id;
        }
        db.Staff.Add(staff);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation()) { return DuplicateKey(); }
        await tx.CommitAsync(ct);

        return CreatedAtAction(nameof(Get), new { id = staff.Id }, ToDto(staff));
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<StaffDto>> Update(int id, UpdateStaffRequest req, CancellationToken ct)
    {
        if (Validate(req.Staff) is { } invalid) return invalid;
        var staff = await db.Staff.Include(s => s.Doctor).SingleOrDefaultAsync(s => s.Id == id, ct);
        if (staff is null) return NotFound();
        if (staff.StaffType != req.Staff.StaffType)
            return Problem("The staff type cannot be changed after creation.", statusCode: StatusCodes.Status400BadRequest);
        if (await DepartmentMissing(req.Staff.DepartmentId, ct)) return DepartmentNotFound();

        Apply(staff, req.Staff);
        staff.IsActive = req.IsActive;
        db.Entry(staff).Property(s => s.RowVersion).OriginalValue = req.RowVersion;

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        try
        {
            await db.SaveChangesAsync(ct);
            await SetLoginEnabled(staff, req.IsActive);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Problem("This record was changed by someone else. Reload and try again.", statusCode: StatusCodes.Status409Conflict);
        }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation()) { return DuplicateKey(); }
        await tx.CommitAsync(ct);
        return ToDto(staff);
    }

    /// <summary>Soft delete: the record stays for history and the login is switched off.</summary>
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var staff = await db.Staff.SingleOrDefaultAsync(s => s.Id == id, ct);
        if (staff is null) return NotFound();
        if (staff.UserId == current.UserId)
            return Problem("You cannot delete your own staff record.", statusCode: StatusCodes.Status400BadRequest);

        staff.IsDeleted = true;
        staff.IsActive = false;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.SaveChangesAsync(ct);
        await SetLoginEnabled(staff, false);
        await tx.CommitAsync(ct);
        return NoContent();
    }

    /// <summary>Doctors and the staff list share the same lookup for booking screens.</summary>
    private async Task SetLoginEnabled(Staff staff, bool enabled)
    {
        if (staff.UserId is null || await users.FindByIdAsync(staff.UserId.ToString()!) is not { } user) return;
        await users.SetLockoutEndDateAsync(user, enabled ? null : DateTimeOffset.MaxValue);
    }

    private static string? RoleFor(StaffType type) => type switch
    {
        StaffType.Doctor => Roles.Doctor,
        StaffType.Nurse => Roles.Nurse,
        StaffType.Receptionist => Roles.Receptionist,
        StaffType.Billing => Roles.Billing,
        StaffType.Admin => Roles.Admin,
        _ => null,
    };

    private ActionResult? Validate(StaffInput i) => (i.StaffType == StaffType.Doctor) != (i.Doctor is not null)
        ? Problem("Doctor details are required for doctors, and only for doctors.", statusCode: StatusCodes.Status400BadRequest)
        : null;

    private async Task<bool> DepartmentMissing(int? id, CancellationToken ct) =>
        id is not null && !await db.Departments.AnyAsync(d => d.Id == id, ct);

    private ActionResult DepartmentNotFound() =>
        Problem("The department does not exist in this branch.", statusCode: StatusCodes.Status400BadRequest);

    private ActionResult DuplicateKey() =>
        Problem("The employee number, license number or email is already in use.", statusCode: StatusCodes.Status409Conflict);

    private ActionResult IdentityProblem(IdentityResult result)
    {
        var errors = result.Errors.GroupBy(e => "login").ToDictionary(g => g.Key, g => g.Select(e => e.Description).ToArray());
        return ValidationProblem(new ValidationProblemDetails(errors));
    }

    private static void Apply(Staff staff, StaffInput i)
    {
        staff.EmployeeNo = i.EmployeeNo.Trim();
        staff.FullName = i.FullName.Trim();
        staff.StaffType = i.StaffType;
        staff.Phone = Blank(i.Phone);
        staff.Email = Blank(i.Email);
        staff.DepartmentId = i.DepartmentId;
        if (i.Doctor is null) return;

        staff.Doctor ??= new Doctor();
        staff.Doctor.Specialty = i.Doctor.Specialty.Trim();
        staff.Doctor.LicenseNo = i.Doctor.LicenseNo.Trim();
        staff.Doctor.DefaultSlotMinutes = i.Doctor.DefaultSlotMinutes;
    }

    private static string? Blank(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    private static StaffDto ToDto(Staff s) => new(
        s.Id, s.EmployeeNo, s.FullName, s.StaffType, s.Phone, s.Email, s.DepartmentId, s.IsActive, s.UserId is not null,
        s.Doctor is null ? null : new DoctorDto(s.Doctor.Id, s.Doctor.Specialty, s.Doctor.LicenseNo, s.Doctor.DefaultSlotMinutes),
        s.RowVersion);
}
