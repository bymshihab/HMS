using System.ComponentModel.DataAnnotations;
using Hms.Api.Common;
using Hms.Api.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Hms.Api.Core;

public record DepartmentDto(int Id, string Name, bool IsActive);
public record CreateDepartmentRequest([Required, StringLength(100)] string Name);

[ApiController, Route("api/departments")]
public class DepartmentsController(HmsDbContext db, ICurrentUser current) : ControllerBase
{
    /// <summary>Departments of every branch the user can access (the query filter does the scoping).</summary>
    [HttpGet]
    public async Task<DepartmentDto[]> List(CancellationToken ct) =>
        await db.Departments.OrderBy(d => d.Name)
            .Select(d => new DepartmentDto(d.Id, d.Name, d.IsActive)).ToArrayAsync(ct);

    [HttpPost, Authorize(Roles = Roles.Admin)]
    public async Task<ActionResult<DepartmentDto>> Create(CreateDepartmentRequest req, CancellationToken ct)
    {
        var dept = new Department { BranchId = current.BranchId!.Value, Name = req.Name.Trim() };
        db.Departments.Add(dept);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation())
        {
            return Problem("A department with this name already exists in the branch.", statusCode: StatusCodes.Status409Conflict);
        }
        return Created($"api/departments/{dept.Id}", new DepartmentDto(dept.Id, dept.Name, dept.IsActive));
    }
}
