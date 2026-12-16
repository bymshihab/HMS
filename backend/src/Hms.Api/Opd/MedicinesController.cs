using Hms.Api.Common;
using Hms.Api.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Hms.Api.Opd;

[ApiController, Route("api/medicines"), Authorize(Roles = Roles.ClinicalRead)]
public class MedicinesController(HmsDbContext db) : ControllerBase
{
    private const int MaxResults = 50;

    /// <summary>Active medicines matching a name prefix (generic names too). Admins can also list inactive ones.</summary>
    [HttpGet]
    public async Task<MedicineDto[]> Search(string? q, bool includeInactive = false, CancellationToken ct = default)
    {
        var query = db.Medicines.AsNoTracking().AsQueryable();
        if (!(includeInactive && User.IsInRole(Roles.Admin))) query = query.Where(m => m.IsActive);
        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            query = query.Where(m => m.Name.StartsWith(term) || (m.GenericName != null && m.GenericName.StartsWith(term)));
        }
        return await query.OrderBy(m => m.Name).ThenBy(m => m.Strength).Take(MaxResults)
            .Select(m => new MedicineDto(m.Id, m.Name, m.GenericName, m.Form, m.Strength, m.IsActive)).ToArrayAsync(ct);
    }

    [HttpPost, Authorize(Roles = Roles.Admin)]
    public Task<ActionResult<MedicineDto>> Create(MedicineInput input, CancellationToken ct) => Save(new Medicine(), input, created: true, ct);

    [HttpPut("{id:int}"), Authorize(Roles = Roles.Admin)]
    public async Task<ActionResult<MedicineDto>> Update(int id, MedicineInput input, CancellationToken ct) =>
        await db.Medicines.SingleOrDefaultAsync(m => m.Id == id, ct) is { } medicine
            ? await Save(medicine, input, created: false, ct) : NotFound();

    private async Task<ActionResult<MedicineDto>> Save(Medicine m, MedicineInput i, bool created, CancellationToken ct)
    {
        m.Name = i.Name.Trim();
        m.GenericName = Blank(i.GenericName);
        m.Form = Blank(i.Form);
        m.Strength = Blank(i.Strength);
        m.IsActive = i.IsActive;
        if (created) db.Medicines.Add(m);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation())
        {
            return Problem("This medicine with the same strength and form already exists.", statusCode: StatusCodes.Status409Conflict);
        }
        var dto = new MedicineDto(m.Id, m.Name, m.GenericName, m.Form, m.Strength, m.IsActive);
        return created ? Created($"api/medicines/{m.Id}", dto) : dto;
    }

    private static string? Blank(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
}
