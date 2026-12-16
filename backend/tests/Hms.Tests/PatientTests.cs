using System.Net;
using System.Net.Http.Json;
using Hms.Api.Common;
using Hms.Api.Core;
using Hms.Api.Patients;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Hms.Tests;

[Collection(ApiCollection.Name)]
public class PatientTests(ApiFixture api)
{
    private static string Unique() => Guid.NewGuid().ToString("N")[..10];

    private static PatientInput NewPatient(string? last = null, string? phone = null, string? nationalId = null) => new(
        FirstName: "Amina", LastName: last ?? "Last" + Unique(), DateOfBirth: new DateOnly(1990, 5, 17), Gender: Gender.F,
        Phone: phone ?? "01" + Random.Shared.NextInt64(100000000, 999999999), Email: null, Address: null,
        NationalId: nationalId, BloodGroup: "O+",
        EmergencyContacts: [new("Karim", "Brother", "01700000000")],
        Allergies: [new("Penicillin", "Rash", AllergySeverity.Severe)]);

    private async Task<HttpClient> ReceptionistAsync() =>
        await api.LoginAsync(await api.CreateUserAsync(Roles.Receptionist, await MainBranch()));

    private Task<int> MainBranch() => api.QueryDbAsync(db => db.Branches.Where(b => b.Code == "MAIN").Select(b => b.Id).SingleAsync());

    private static async Task<PatientDetail> Register(HttpClient client, PatientInput input, bool confirm = false)
    {
        var response = await client.PostAsJsonAsync("/api/patients", new RegisterPatientRequest(input, confirm), ApiFixture.Json);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<PatientDetail>(ApiFixture.Json))!;
    }

    [Fact]
    public async Task Registering_generates_an_mrn_and_keeps_children()
    {
        var client = await ReceptionistAsync();
        var patient = await Register(client, NewPatient());

        Assert.Matches(@"^MRN\d{6,}$", patient.Mrn);
        var loaded = await client.GetFromJsonAsync<PatientDetail>($"/api/patients/{patient.Id}", ApiFixture.Json);
        Assert.Equal("Penicillin", loaded!.Allergies.Single().Allergen);
        Assert.Equal("Karim", loaded.EmergencyContacts.Single().Name);
    }

    [Fact]
    public async Task Search_finds_by_name_phone_and_mrn()
    {
        var client = await ReceptionistAsync();
        var last = "Search" + Unique();
        var patient = await Register(client, NewPatient(last: last, phone: "0188" + Random.Shared.Next(1000000, 9999999)));

        foreach (var q in new[] { last, $"amina {last[..9]}", patient.Phone, patient.Mrn, patient.Mrn[3..] })
        {
            var result = await client.GetFromJsonAsync<PagedResult<PatientSummary>>($"/api/patients?q={q}", ApiFixture.Json);
            Assert.Contains(result!.Items, p => p.Id == patient.Id);
        }
    }

    [Fact]
    public async Task A_likely_duplicate_is_warned_about_and_can_be_confirmed()
    {
        var client = await ReceptionistAsync();
        var original = NewPatient();
        await Register(client, original);

        var again = await client.PostAsJsonAsync("/api/patients", new RegisterPatientRequest(original), ApiFixture.Json);
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        var warning = await again.Content.ReadFromJsonAsync<DuplicateWarning>(ApiFixture.Json);
        Assert.Single(warning!.Candidates);

        await Register(client, original, confirm: true);
    }

    [Fact]
    public async Task A_national_id_can_only_be_registered_once()
    {
        var client = await ReceptionistAsync();
        var nid = "NID" + Unique();
        await Register(client, NewPatient(nationalId: nid));
        var second = await client.PostAsJsonAsync("/api/patients",
            new RegisterPatientRequest(NewPatient(nationalId: nid), ConfirmNotDuplicate: true), ApiFixture.Json);
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
    }

    [Fact]
    public async Task Roles_are_enforced()
    {
        var main = await MainBranch();
        var nurse = await api.LoginAsync(await api.CreateUserAsync(Roles.Nurse, main));
        var management = await api.LoginAsync(await api.CreateUserAsync(Roles.Management, main));
        var receptionist = await ReceptionistAsync();
        var patient = await Register(receptionist, NewPatient());

        Assert.Equal(HttpStatusCode.OK, (await nurse.GetAsync($"/api/patients/{patient.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await nurse.PostAsJsonAsync("/api/patients", new RegisterPatientRequest(NewPatient()), ApiFixture.Json)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await management.GetAsync("/api/patients")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await receptionist.DeleteAsync($"/api/patients/{patient.Id}")).StatusCode);
    }

    [Fact]
    public async Task Updating_with_a_stale_version_is_a_conflict()
    {
        var client = await ReceptionistAsync();
        var patient = await Register(client, NewPatient());
        var edit = NewPatient(last: "Edited" + Unique());

        var ok = await client.PutAsJsonAsync($"/api/patients/{patient.Id}", new UpdatePatientRequest(edit, patient.RowVersion), ApiFixture.Json);
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);

        var stale = await client.PutAsJsonAsync($"/api/patients/{patient.Id}", new UpdatePatientRequest(edit, patient.RowVersion), ApiFixture.Json);
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
    }

    [Fact]
    public async Task Delete_is_soft_and_everything_is_audited()
    {
        var receptionist = await ReceptionistAsync();
        var admin = await api.LoginAdminAsync();
        var patient = await Register(receptionist, NewPatient());
        await receptionist.GetAsync($"/api/patients/{patient.Id}");

        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"/api/patients/{patient.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await receptionist.GetAsync($"/api/patients/{patient.Id}")).StatusCode);

        var id = patient.Id.ToString();
        var trail = await api.QueryDbAsync(db => db.AuditLogs.Where(a => a.EntityName == "Patient" && a.EntityId == id)
            .OrderBy(a => a.Id).Select(a => new { a.Action, a.UserId }).ToListAsync());
        Assert.Equal([AuditAction.Create, AuditAction.View, AuditAction.Delete], trail.Select(t => t.Action));
        Assert.All(trail, t => Assert.NotNull(t.UserId));

        var stillThere = await api.QueryDbAsync(db => db.Patients.IgnoreQueryFilters().AnyAsync(p => p.Id == patient.Id && p.IsDeleted));
        Assert.True(stillThere);
    }

    [Fact]
    public async Task A_future_date_of_birth_is_rejected()
    {
        var client = await ReceptionistAsync();
        var bad = NewPatient() with { DateOfBirth = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1)) };
        var response = await client.PostAsJsonAsync("/api/patients", new RegisterPatientRequest(bad), ApiFixture.Json);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
