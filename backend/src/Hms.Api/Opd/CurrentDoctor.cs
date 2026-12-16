using Hms.Api.Common;
using Hms.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace Hms.Api.Opd;

/// <summary>The doctor record behind the signed-in user, if they are one.</summary>
public sealed class CurrentDoctor(HmsDbContext db, ICurrentUser user)
{
    private int? _id;
    private bool _loaded;

    public async Task<int?> IdAsync(CancellationToken ct)
    {
        if (_loaded) return _id;
        var userId = user.UserId;
        _id = userId is null ? null
            : await db.Doctors.Where(d => d.Staff.UserId == userId).Select(d => (int?)d.Id).SingleOrDefaultAsync(ct);
        _loaded = true;
        return _id;
    }
}
