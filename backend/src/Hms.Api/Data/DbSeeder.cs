using Hms.Api.Billing;
using Hms.Api.Common;
using Hms.Api.Core;
using Hms.Api.Opd;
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

        if (!await db.Services.AnyAsync())
        {
            db.Services.AddRange(
                new Service { Code = "CONS-GEN", Name = "General Consultation", Category = ServiceCategory.Consultation, Price = 50m },
                new Service { Code = "BED-GEN", Name = "General Ward Bed (per day)", Category = ServiceCategory.Bed, Price = 80m },
                new Service { Code = "BED-PVT", Name = "Private Room (per day)", Category = ServiceCategory.Bed, Price = 200m },
                new Service { Code = "BED-ICU", Name = "ICU Bed (per day)", Category = ServiceCategory.Bed, Price = 600m });
            await db.SaveChangesAsync();
        }

        if (!await db.Medicines.AnyAsync())
        {
            db.Medicines.AddRange(
                M("Paracetamol", "Paracetamol", "tablet", "500mg"), M("Ibuprofen", "Ibuprofen", "tablet", "400mg"),
                M("Amoxicillin", "Amoxicillin", "capsule", "500mg"), M("Azithromycin", "Azithromycin", "tablet", "500mg"),
                M("Omeprazole", "Omeprazole", "capsule", "20mg"), M("Cetirizine", "Cetirizine", "tablet", "10mg"),
                M("Metformin", "Metformin", "tablet", "500mg"), M("Amlodipine", "Amlodipine", "tablet", "5mg"),
                M("Salbutamol", "Salbutamol", "inhaler", "100mcg"), M("ORS", "Oral rehydration salts", "sachet", null));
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

    private static Medicine M(string name, string generic, string form, string? strength) =>
        new() { Name = name, GenericName = generic, Form = form, Strength = strength };

    private static void ThrowIfFailed(this IdentityResult r)
    {
        if (!r.Succeeded) throw new InvalidOperationException(string.Join("; ", r.Errors.Select(e => e.Description)));
    }
}
