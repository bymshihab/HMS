using System.Net;
using System.Net.Http.Json;
using Hms.Api.Common;
using Hms.Api.Core;
using Hms.Api.Opd;
using Xunit;

namespace Hms.Tests;

[Collection(ApiCollection.Name)]
public class StaffTests(ApiFixture api)
{
    private static string Unique() => Guid.NewGuid().ToString("N")[..10];

    internal static CreateStaffRequest NewDoctor(string? email = null) => new(
        new StaffInput("EMP" + Unique(), "Dr " + Unique(), StaffType.Doctor, null, null, null,
            new DoctorInput("Cardiology", "LIC" + Unique(), 20)),
        email is null ? null : new LoginInput(email, "Passw0rd!x"));

    [Fact]
    public async Task A_doctor_can_be_created_with_a_working_login()
    {
        var admin = await api.LoginAdminAsync();
        var email = $"doc{Unique()}@hms.test";
        var response = await admin.PostAsJsonAsync("/api/staff", NewDoctor(email), ApiFixture.Json);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var staff = (await response.Content.ReadFromJsonAsync<StaffDto>(ApiFixture.Json))!;
        Assert.True(staff.HasLogin);
        Assert.Equal(20, staff.Doctor!.DefaultSlotMinutes);

        var doctor = await api.LoginAsync(email);
        var me = await doctor.GetFromJsonAsync<UserDto>("/api/auth/me", ApiFixture.Json);
        Assert.Equal([Roles.Doctor], me!.Roles);
        var doctors = await doctor.GetFromJsonAsync<DoctorSummary[]>("/api/doctors", ApiFixture.Json);
        Assert.Contains(doctors!, d => d.Id == staff.Doctor.Id);
    }

    [Fact]
    public async Task Doctor_details_are_required_for_doctors_only()
    {
        var admin = await api.LoginAdminAsync();
        var noDetails = NewDoctor() with { Staff = NewDoctor().Staff with { Doctor = null } };
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync("/api/staff", noDetails, ApiFixture.Json)).StatusCode);

        var nurseWithDetails = NewDoctor() with { Staff = NewDoctor().Staff with { StaffType = StaffType.Nurse } };
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync("/api/staff", nurseWithDetails, ApiFixture.Json)).StatusCode);
    }

    [Fact]
    public async Task Duplicate_employee_numbers_are_a_conflict_and_leave_no_orphan_login()
    {
        var admin = await api.LoginAdminAsync();
        var first = NewDoctor();
        await admin.PostAsJsonAsync("/api/staff", first, ApiFixture.Json);

        var email = $"orphan{Unique()}@hms.test";
        var clash = NewDoctor(email) with { Staff = NewDoctor().Staff with { EmployeeNo = first.Staff.EmployeeNo } };
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PostAsJsonAsync("/api/staff", clash, ApiFixture.Json)).StatusCode);

        var login = await api.CreateClient().PostAsJsonAsync("/api/auth/login", new LoginRequest(email, "Passw0rd!x", null), ApiFixture.Json);
        Assert.Equal(HttpStatusCode.Unauthorized, login.StatusCode);
    }

    [Fact]
    public async Task Deleting_staff_switches_off_their_login()
    {
        var admin = await api.LoginAdminAsync();
        var email = $"gone{Unique()}@hms.test";
        var staff = (await (await admin.PostAsJsonAsync("/api/staff", NewDoctor(email), ApiFixture.Json))
            .Content.ReadFromJsonAsync<StaffDto>(ApiFixture.Json))!;

        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"/api/staff/{staff.Id}")).StatusCode);

        var login = await api.CreateClient().PostAsJsonAsync("/api/auth/login", new LoginRequest(email, "Passw0rd!x", null), ApiFixture.Json);
        Assert.Equal(HttpStatusCode.Unauthorized, login.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync($"/api/staff/{staff.Id}")).StatusCode);
    }

    [Fact]
    public async Task Staff_of_another_branch_is_invisible()
    {
        var other = await api.CreateBranchAsync("S" + Unique()[..8]);
        var otherAdmin = await api.LoginAsync(await api.CreateUserAsync(Roles.Admin, other));
        var admin = await api.LoginAdminAsync();
        var staff = (await (await admin.PostAsJsonAsync("/api/staff", NewDoctor(), ApiFixture.Json))
            .Content.ReadFromJsonAsync<StaffDto>(ApiFixture.Json))!;

        Assert.Equal(HttpStatusCode.NotFound, (await otherAdmin.GetAsync($"/api/staff/{staff.Id}")).StatusCode);
        var doctors = await otherAdmin.GetFromJsonAsync<DoctorSummary[]>("/api/doctors", ApiFixture.Json);
        Assert.Empty(doctors!);
    }

    [Fact]
    public async Task Only_admins_manage_staff_and_schedules()
    {
        var nurse = await api.LoginAsync(await api.CreateUserAsync(Roles.Nurse, await MainBranch()));
        Assert.Equal(HttpStatusCode.Forbidden, (await nurse.GetAsync("/api/staff")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await nurse.PutAsJsonAsync("/api/doctors/1/schedule", new SetScheduleRequest([]), ApiFixture.Json)).StatusCode);
    }

    [Fact]
    public async Task A_weekly_schedule_is_replaced_as_a_whole_and_overlaps_are_rejected()
    {
        var admin = await api.LoginAdminAsync();
        var doctorId = (await (await admin.PostAsJsonAsync("/api/staff", NewDoctor(), ApiFixture.Json))
            .Content.ReadFromJsonAsync<StaffDto>(ApiFixture.Json))!.Doctor!.Id;

        var week = new SetScheduleRequest([
            new(DayOfWeek.Monday, new(9, 0), new(12, 0), 20),
            new(DayOfWeek.Monday, new(14, 0), new(17, 0), 20),
            new(DayOfWeek.Tuesday, new(9, 0), new(12, 0), 30)]);
        Assert.Equal(HttpStatusCode.OK, (await admin.PutAsJsonAsync($"/api/doctors/{doctorId}/schedule", week, ApiFixture.Json)).StatusCode);

        var overlapping = new SetScheduleRequest([
            new(DayOfWeek.Friday, new(9, 0), new(12, 0), 20), new(DayOfWeek.Friday, new(11, 0), new(13, 0), 20)]);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsJsonAsync($"/api/doctors/{doctorId}/schedule", overlapping, ApiFixture.Json)).StatusCode);

        var tooShort = new SetScheduleRequest([new(DayOfWeek.Friday, new(9, 0), new(9, 10), 20)]);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsJsonAsync($"/api/doctors/{doctorId}/schedule", tooShort, ApiFixture.Json)).StatusCode);

        // The rejected requests changed nothing.
        var saved = await admin.GetFromJsonAsync<ScheduleEntryDto[]>($"/api/doctors/{doctorId}/schedule", ApiFixture.Json);
        Assert.Equal(3, saved!.Length);

        await admin.PutAsJsonAsync($"/api/doctors/{doctorId}/schedule", new SetScheduleRequest([week.Entries[2]]), ApiFixture.Json);
        saved = await admin.GetFromJsonAsync<ScheduleEntryDto[]>($"/api/doctors/{doctorId}/schedule", ApiFixture.Json);
        Assert.Single(saved!);
    }

    private Task<int> MainBranch() => api.MainBranchIdAsync();
}
