using System.Net;
using System.Net.Http.Json;
using Hms.Api.Core;
using Xunit;

namespace Hms.Tests;

[Collection(ApiCollection.Name)]
public class AuthTests(ApiFixture api)
{
    [Fact]
    public async Task Endpoints_require_a_token()
    {
        var response = await api.CreateClient().GetAsync("/api/patients");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Wrong_password_is_rejected()
    {
        var response = await api.CreateClient().PostAsJsonAsync("/api/auth/login",
            new LoginRequest("admin@hms.local", "nope", null), ApiFixture.Json);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Login_returns_roles_and_active_branch()
    {
        var client = await api.LoginAdminAsync();
        var me = await client.GetFromJsonAsync<UserDto>("/api/auth/me", ApiFixture.Json);
        Assert.Contains("Admin", me!.Roles);
        Assert.Equal("MAIN", me.Branches.Single(b => b.Id == me.ActiveBranchId).Code);
    }

    [Fact]
    public async Task Cannot_log_into_a_branch_you_are_not_assigned_to()
    {
        var other = await api.CreateBranchAsync("X" + Guid.NewGuid().ToString("N")[..8]);
        var email = await api.CreateUserAsync("Nurse", await MainBranchId());
        var response = await api.CreateClient().PostAsJsonAsync("/api/auth/login",
            new LoginRequest(email, ApiFixture.Password, other), ApiFixture.Json);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Refresh_rotates_the_token_and_a_replayed_token_ends_the_session()
    {
        var login = await api.CreateClient().PostAsJsonAsync("/api/auth/login",
            new LoginRequest("admin@hms.local", "Admin#12345", null), ApiFixture.Json);
        var first = (await login.Content.ReadFromJsonAsync<AuthResponse>(ApiFixture.Json))!;

        var refreshed = await api.CreateClient().PostAsJsonAsync("/api/auth/refresh", new RefreshRequest(first.RefreshToken), ApiFixture.Json);
        Assert.Equal(HttpStatusCode.OK, refreshed.StatusCode);
        var second = (await refreshed.Content.ReadFromJsonAsync<AuthResponse>(ApiFixture.Json))!;

        var replay = await api.CreateClient().PostAsJsonAsync("/api/auth/refresh", new RefreshRequest(first.RefreshToken), ApiFixture.Json);
        Assert.Equal(HttpStatusCode.Unauthorized, replay.StatusCode);

        var afterTheft = await api.CreateClient().PostAsJsonAsync("/api/auth/refresh", new RefreshRequest(second.RefreshToken), ApiFixture.Json);
        Assert.Equal(HttpStatusCode.Unauthorized, afterTheft.StatusCode);
    }

    private Task<int> MainBranchId() =>
        api.QueryDbAsync(db => Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions
            .SingleAsync(db.Branches.Where(b => b.Code == "MAIN").Select(b => b.Id)));
}
