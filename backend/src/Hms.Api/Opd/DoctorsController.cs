using System.ComponentModel.DataAnnotations;
using Hms.Api.Common;
using Hms.Api.Core;
using Hms.Api.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Hms.Api.Opd;

public record ScheduleEntryDto(
    DayOfWeek DayOfWeek, TimeOnly StartTime, TimeOnly EndTime, [Range(5, 120)] short SlotMinutes);

public record SetScheduleRequest([Required] List<ScheduleEntryDto> Entries);

[ApiController, Route("api/doctors"), Authorize(Roles = Roles.DoctorLookup)]
public class DoctorsController(HmsDbContext db) : ControllerBase
{
    /// <summary>Active doctors of the user's branches.</summary>
    [HttpGet]
    public async Task<DoctorSummary[]> List(CancellationToken ct) =>
        await db.Doctors.AsNoTracking().Where(d => d.Staff.IsActive)
            .OrderBy(d => d.Staff.FullName)
            .Select(d => new DoctorSummary(d.Id, d.Staff.FullName, d.Specialty, d.DefaultSlotMinutes))
            .ToArrayAsync(ct);

    [HttpGet("{id:int}/schedule")]
    public async Task<ActionResult<ScheduleEntryDto[]>> GetSchedule(int id, CancellationToken ct)
    {
        if (!await db.Doctors.AnyAsync(d => d.Id == id, ct)) return NotFound();
        return await db.DoctorSchedules.AsNoTracking().Where(s => s.DoctorId == id && s.IsActive)
            .OrderBy(s => s.DayOfWeek).ThenBy(s => s.StartTime)
            .Select(s => new ScheduleEntryDto(s.DayOfWeek, s.StartTime, s.EndTime, s.SlotMinutes))
            .ToArrayAsync(ct);
    }

    /// <summary>Replaces the doctor's whole weekly schedule.</summary>
    [HttpPut("{id:int}/schedule"), Authorize(Roles = Roles.Admin)]
    public async Task<ActionResult<ScheduleEntryDto[]>> SetSchedule(int id, SetScheduleRequest req, CancellationToken ct)
    {
        var doctor = await db.Doctors.Include(d => d.Staff).SingleOrDefaultAsync(d => d.Id == id, ct);
        if (doctor is null) return NotFound();
        if (ScheduleError(req.Entries) is { } error) return ValidationProblem(new ValidationProblemDetails { Errors = { ["entries"] = [error] } });

        var existing = await db.DoctorSchedules.Where(s => s.DoctorId == id).ToListAsync(ct);
        db.DoctorSchedules.RemoveRange(existing);
        db.DoctorSchedules.AddRange(req.Entries.Select(e => new DoctorSchedule
        {
            DoctorId = id, BranchId = doctor.Staff.BranchId, DayOfWeek = e.DayOfWeek,
            StartTime = e.StartTime, EndTime = e.EndTime, SlotMinutes = e.SlotMinutes,
        }));
        await db.SaveChangesAsync(ct);
        return req.Entries.OrderBy(e => e.DayOfWeek).ThenBy(e => e.StartTime).ToArray();
    }

    /// <summary>Each window must hold at least one slot and windows on the same day must not overlap.</summary>
    private static string? ScheduleError(List<ScheduleEntryDto> entries)
    {
        foreach (var e in entries)
        {
            if (e.EndTime <= e.StartTime) return "A window must end after it starts.";
            if ((e.EndTime - e.StartTime).TotalMinutes < e.SlotMinutes) return "A window must be at least one slot long.";
        }
        foreach (var day in entries.GroupBy(e => e.DayOfWeek))
        {
            var ordered = day.OrderBy(e => e.StartTime).ToList();
            for (var i = 1; i < ordered.Count; i++)
                if (ordered[i].StartTime < ordered[i - 1].EndTime) return $"Windows on {day.Key} overlap.";
        }
        return null;
    }
}
