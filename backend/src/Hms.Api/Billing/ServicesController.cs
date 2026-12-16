using Hms.Api.Common;
using Hms.Api.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Hms.Api.Billing;

public record ServiceDto(int Id, string Code, string Name, ServiceCategory Category, decimal Price, bool IsActive);

[ApiController, Route("api/services"), Authorize(Roles = Roles.Admin)]
public class ServicesController(HmsDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<ServiceDto[]> List(ServiceCategory? category, CancellationToken ct) =>
        await db.Services.AsNoTracking().Where(s => s.IsActive && (category == null || s.Category == category))
            .OrderBy(s => s.Code).Select(s => new ServiceDto(s.Id, s.Code, s.Name, s.Category, s.Price, s.IsActive)).ToArrayAsync(ct);
}
