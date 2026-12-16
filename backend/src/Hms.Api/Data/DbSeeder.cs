using Hms.Api.Common;
using Hms.Api.Core;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Hms.Api.Data;

/// <summary>Idempotent reference data: roles, the first branch, and an admin login.</summary>
public static class DbSeeder
{
    public static async Task SeedAsync(IServiceProvider services, string adminEmail, string adminPassword)
    {
        var db = services.GetRequiredService<HmsDbContext>();
        var roles = services.GetRequiredService<RoleManager<AppRole>>();
        var users = services.GetRequiredService<UserManager<AppUser>>();

        foreach (var role in Roles.All)
            if (!await roles.RoleExistsAsync(role))
                (await roles.CreateAsync(new AppRole { Name = role })).ThrowIfFailed();

        var main = await db.Branches.SingleOrDefaultAsync(b => b.Code == "MAIN");
        if (main is null)
        {
            main = new Branch { Code = "MAIN", Name = "Main Hospital" };
            db.Branches.Add(main);
            await db.SaveChangesAsync();
        }

        var admin = await users.FindByEmailAsync(adminEmail);
        if (admin is null)
        {
            admin = new AppUser { UserName = adminEmail, Email = adminEmail, EmailConfirmed = true, FullName = "System Admin" };
            (await users.CreateAsync(admin, adminPassword)).ThrowIfFailed();
            (await users.AddToRoleAsync(admin, Roles.Admin)).ThrowIfFailed();
            db.UserBranches.Add(new UserBranch { UserId = admin.Id, BranchId = main.Id, IsDefault = true });
            await db.SaveChangesAsync();
        }
    }

    private static void ThrowIfFailed(this IdentityResult r)
    {
        if (!r.Succeeded) throw new InvalidOperationException(string.Join("; ", r.Errors.Select(e => e.Description)));
    }
}
