using System.ComponentModel.DataAnnotations;
using Hms.Api.Billing;
using Hms.Api.Common;
using Hms.Api.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Hms.Api.Ipd;

public record WardInput([Required, StringLength(100)] string Name, WardType WardType, bool IsActive = true);
public record WardDto(int Id, string Name, WardType WardType, bool IsActive);
public record BedInput([Required, StringLength(20)] string BedNo, int ServiceId);
public record BedStatusRequest(BedStatus Status, [Required] byte[] RowVersion);

public record BoardBed(int Id, string BedNo, BedStatus Status, string ServiceName, long? AdmissionId, string? PatientName, string? Mrn, DateTime? OccupiedSince, byte[] RowVersion);
public record BoardWard(int Id, string Name, WardType WardType, List<BoardBed> Beds);
public record Occupancy(int Total, int Occupied, int Available, int Cleaning, int Maintenance);
public record BoardDto(List<BoardWard> Wards, Occupancy Summary);

[ApiController, Route("api/ipd")]
public class WardsController(HmsDbContext db) : ControllerBase
{
    /// <summary>Every ward with its beds and who is in them. The screen polls this every few seconds.</summary>
    [HttpGet("board"), Authorize(Roles = Roles.IpdRead)]
    public async Task<BoardDto> Board(CancellationToken ct)
    {
        var wards = await db.Wards.AsNoTracking().Where(w => w.IsActive).OrderBy(w => w.Name).ToListAsync(ct);
        var beds = await db.Beds.AsNoTracking().OrderBy(b => b.BedNo).ToListAsync(ct);
        var serviceNames = await db.Services.AsNoTracking().ToDictionaryAsync(s => s.Id, s => s.Name, ct);
        var stays = await (from a in db.BedAssignments.AsNoTracking()
                           where a.ToAt == null
                           join p in db.Patients on a.Admission.PatientId equals p.Id
                           select new { a.BedId, a.AdmissionId, a.FromAt, Name = p.FirstName + " " + p.LastName, p.Mrn })
            .ToDictionaryAsync(x => x.BedId, ct);

        var board = wards.Select(w => new BoardWard(w.Id, w.Name, w.WardType, [.. beds.Where(b => b.WardId == w.Id).Select(b =>
        {
            stays.TryGetValue(b.Id, out var stay);
            return new BoardBed(b.Id, b.BedNo, b.Status, serviceNames.GetValueOrDefault(b.ServiceId, ""),
                stay?.AdmissionId, stay?.Name, stay?.Mrn, stay?.FromAt, b.RowVersion);
        })])).ToList();

        var all = board.SelectMany(w => w.Beds).ToList();
        int Count(BedStatus s) => all.Count(b => b.Status == s);
        return new BoardDto(board, new Occupancy(all.Count, Count(BedStatus.Occupied), Count(BedStatus.Available),
            Count(BedStatus.Cleaning), Count(BedStatus.Maintenance)));
    }

    [HttpGet("wards"), Authorize(Roles = Roles.IpdRead)]
    public async Task<WardDto[]> Wards(CancellationToken ct) =>
        await db.Wards.AsNoTracking().OrderBy(w => w.Name).Select(w => new WardDto(w.Id, w.Name, w.WardType, w.IsActive)).ToArrayAsync(ct);

    [HttpPost("wards"), Authorize(Roles = Roles.Admin)]
    public async Task<ActionResult<WardDto>> CreateWard(WardInput input, [FromServices] ICurrentUser current, CancellationToken ct)
    {
        var ward = new Ward { BranchId = current.BranchId!.Value, Name = input.Name.Trim(), WardType = input.WardType, IsActive = input.IsActive };
        db.Wards.Add(ward);
        return await Save(ct) ?? Created($"api/ipd/wards/{ward.Id}", new WardDto(ward.Id, ward.Name, ward.WardType, ward.IsActive));
    }

    [HttpPut("wards/{id:int}"), Authorize(Roles = Roles.Admin)]
    public async Task<ActionResult<WardDto>> UpdateWard(int id, WardInput input, CancellationToken ct)
    {
        var ward = await db.Wards.SingleOrDefaultAsync(w => w.Id == id, ct);
        if (ward is null) return NotFound();
        ward.Name = input.Name.Trim();
        ward.WardType = input.WardType;
        ward.IsActive = input.IsActive;
        if (await Save(ct) is { } conflict) return conflict;
        return new WardDto(ward.Id, ward.Name, ward.WardType, ward.IsActive);
    }

    [HttpPost("wards/{wardId:int}/beds"), Authorize(Roles = Roles.Admin)]
    public async Task<ActionResult> CreateBed(int wardId, BedInput input, CancellationToken ct)
    {
        var ward = await db.Wards.SingleOrDefaultAsync(w => w.Id == wardId, ct);
        if (ward is null) return NotFound();
        if (!await BedService(input.ServiceId, ct)) return BadService();

        var bed = new Bed { WardId = wardId, BranchId = ward.BranchId, BedNo = input.BedNo.Trim(), ServiceId = input.ServiceId };
        db.Beds.Add(bed);
        return await Save(ct) ?? Created($"api/ipd/beds/{bed.Id}", new { bed.Id });
    }

    [HttpPut("beds/{id:int}"), Authorize(Roles = Roles.Admin)]
    public async Task<ActionResult> UpdateBed(int id, BedInput input, CancellationToken ct)
    {
        var bed = await db.Beds.SingleOrDefaultAsync(b => b.Id == id, ct);
        if (bed is null) return NotFound();
        if (!await BedService(input.ServiceId, ct)) return BadService();
        bed.BedNo = input.BedNo.Trim();
        bed.ServiceId = input.ServiceId;
        return await Save(ct) ?? NoContent();
    }

    /// <summary>Nurses mark a bed clean (Available) or take it in and out of Maintenance. Occupied is never set by hand.</summary>
    [HttpPost("beds/{id:int}/status"), Authorize(Roles = Roles.IpdBeds)]
    public async Task<ActionResult> SetStatus(int id, BedStatusRequest req, CancellationToken ct)
    {
        var bed = await db.Beds.SingleOrDefaultAsync(b => b.Id == id, ct);
        if (bed is null) return NotFound();
        bed.SetStatus(req.Status);
        db.Entry(bed).Property(b => b.RowVersion).OriginalValue = req.RowVersion;
        return await Save(ct) ?? NoContent();
    }

    private Task<bool> BedService(int serviceId, CancellationToken ct) =>
        db.Services.AnyAsync(s => s.Id == serviceId && s.Category == ServiceCategory.Bed && s.IsActive, ct);

    private ActionResult BadService() =>
        Problem("Choose an active bed service.", statusCode: StatusCodes.Status400BadRequest);

    /// <summary>Saves; returns a 409 result on a duplicate name or a stale version, otherwise null.</summary>
    private async Task<ActionResult?> Save(CancellationToken ct)
    {
        try { await db.SaveChangesAsync(ct); return null; }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation())
        {
            return Problem("A ward or bed with this name already exists.", statusCode: StatusCodes.Status409Conflict);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Problem("The bed changed meanwhile. Reload and try again.", statusCode: StatusCodes.Status409Conflict);
        }
    }
}
