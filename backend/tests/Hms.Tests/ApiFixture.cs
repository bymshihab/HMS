using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Hms.Api.Core;
using Hms.Api.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.MsSql;
using Xunit;

namespace Hms.Tests;

/// <summary>The real API on a throwaway SQL Server 2022 container. Shared by all tests.</summary>
public sealed class ApiFixture : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string Password = "Passw0rd!x";
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly MsSqlContainer _sql = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest").Build();

    public async Task InitializeAsync()
    {
        await _sql.StartAsync();
        _ = Server; // builds the host: migrates and seeds MAIN + admin
    }

    public new async Task DisposeAsync()
    {
        await base.DisposeAsync();
        await _sql.DisposeAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder) =>
        builder.UseSetting("ConnectionStrings:Default", _sql.GetConnectionString());

    public Task<int> MainBranchIdAsync() =>
        QueryDbAsync(db => Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions
            .SingleAsync(db.Branches.Where(b => b.Code == "MAIN").Select(b => b.Id)));

    public async Task<int> CreateBranchAsync(string code)
    {
        await using var scope = Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<HmsDbContext>();
        var branch = new Branch { Code = code, Name = "Branch " + code };
        db.Branches.Add(branch);
        await db.SaveChangesAsync();
        return branch.Id;
    }

    public async Task<string> CreateUserAsync(string role, params int[] branchIds)
    {
        await using var scope = Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        var db = scope.ServiceProvider.GetRequiredService<HmsDbContext>();
        var email = $"{role.ToLower()}-{Guid.NewGuid():N}@hms.test";
        var user = new AppUser { UserName = email, Email = email, FullName = role + " user" };
        (await users.CreateAsync(user, Password)).ThrowIfFailed();
        (await users.AddToRoleAsync(user, role)).ThrowIfFailed();
        db.UserBranches.AddRange(branchIds.Select((id, i) => new UserBranch { UserId = user.Id, BranchId = id, IsDefault = i == 0 }));
        await db.SaveChangesAsync();
        return email;
    }

    public async Task<HttpClient> LoginAsync(string email, string password = Password, int? branchId = null)
    {
        var client = CreateClient();
        var response = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(email, password, branchId), Json);
        response.EnsureSuccessStatusCode();
        var auth = (await response.Content.ReadFromJsonAsync<AuthResponse>(Json))!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);
        return client;
    }

    public Task<HttpClient> LoginAdminAsync() => LoginAsync("admin@hms.local", "Admin#12345");

    public async Task<T> QueryDbAsync<T>(Func<HmsDbContext, Task<T>> query)
    {
        await using var scope = Services.CreateAsyncScope();
        return await query(scope.ServiceProvider.GetRequiredService<HmsDbContext>());
    }
}

internal static class IdentityResultExtensions
{
    public static void ThrowIfFailed(this IdentityResult r)
    {
        if (!r.Succeeded) throw new InvalidOperationException(string.Join("; ", r.Errors.Select(e => e.Description)));
    }
}

[CollectionDefinition(Name)]
public class ApiCollection : ICollectionFixture<ApiFixture>
{
    public const string Name = "api";
}
