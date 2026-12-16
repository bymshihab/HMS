using System.Net;
using System.Net.Http.Json;
using Hms.Api.Common;
using Hms.Api.Core;
using Xunit;

namespace Hms.Tests;

[Collection(ApiCollection.Name)]
public class BranchIsolationTests(ApiFixture api)
{
    [Fact]
    public async Task A_user_only_sees_data_of_their_own_branches()
    {
        var branchA = await api.CreateBranchAsync("A" + Guid.NewGuid().ToString("N")[..8]);
        var branchB = await api.CreateBranchAsync("B" + Guid.NewGuid().ToString("N")[..8]);
        var adminA = await api.LoginAsync(await api.CreateUserAsync(Roles.Admin, branchA));
        var adminB = await api.LoginAsync(await api.CreateUserAsync(Roles.Admin, branchB));

        Assert.Equal(HttpStatusCode.Created, (await adminA.PostAsJsonAsync("/api/departments", new CreateDepartmentRequest("Cardiology"), ApiFixture.Json)).StatusCode);
        // The same name in another branch is a different department.
        Assert.Equal(HttpStatusCode.Created, (await adminB.PostAsJsonAsync("/api/departments", new CreateDepartmentRequest("Cardiology"), ApiFixture.Json)).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await adminB.PostAsJsonAsync("/api/departments", new CreateDepartmentRequest("Oncology"), ApiFixture.Json)).StatusCode);

        var seenByA = await adminA.GetFromJsonAsync<DepartmentDto[]>("/api/departments", ApiFixture.Json);
        var seenByB = await adminB.GetFromJsonAsync<DepartmentDto[]>("/api/departments", ApiFixture.Json);
        Assert.Equal(["Cardiology"], seenByA!.Select(d => d.Name));
        Assert.Equal(["Cardiology", "Oncology"], seenByB!.Select(d => d.Name));
    }

    [Fact]
    public async Task A_duplicate_department_name_in_the_same_branch_is_a_conflict()
    {
        var branch = await api.CreateBranchAsync("D" + Guid.NewGuid().ToString("N")[..8]);
        var admin = await api.LoginAsync(await api.CreateUserAsync(Roles.Admin, branch));
        await admin.PostAsJsonAsync("/api/departments", new CreateDepartmentRequest("Surgery"), ApiFixture.Json);
        var again = await admin.PostAsJsonAsync("/api/departments", new CreateDepartmentRequest("Surgery"), ApiFixture.Json);
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
    }

    [Fact]
    public async Task A_user_with_two_branches_sees_both()
    {
        var branchA = await api.CreateBranchAsync("M" + Guid.NewGuid().ToString("N")[..8]);
        var branchB = await api.CreateBranchAsync("N" + Guid.NewGuid().ToString("N")[..8]);
        var email = await api.CreateUserAsync(Roles.Admin, branchA, branchB);
        var inA = await api.LoginAsync(email, branchId: branchA);
        var inB = await api.LoginAsync(email, branchId: branchB);
        await inA.PostAsJsonAsync("/api/departments", new CreateDepartmentRequest("Alpha"), ApiFixture.Json);
        await inB.PostAsJsonAsync("/api/departments", new CreateDepartmentRequest("Beta"), ApiFixture.Json);

        var seen = await inA.GetFromJsonAsync<DepartmentDto[]>("/api/departments", ApiFixture.Json);
        Assert.Equal(["Alpha", "Beta"], seen!.Select(d => d.Name));
    }
}
