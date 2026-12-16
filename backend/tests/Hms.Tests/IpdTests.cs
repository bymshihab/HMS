using System.Net;
using System.Net.Http.Json;
using Hms.Api.Billing;
using Hms.Api.Common;
using Hms.Api.Ipd;
using Xunit;

namespace Hms.Tests;

/// <summary>The bed and admission rules without a database.</summary>
public class IpdDomainTests
{
    private static Bed NewBed(int id = 1, int branch = 1) => new() { Id = id, BranchId = branch, BedNo = "B" + id };
    private static Admission NewAdmission(int branch = 1) => new() { BranchId = branch };
    private static readonly DateTime Now = new(2026, 1, 1, 8, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Admit_occupies_the_bed_and_opens_an_assignment()
    {
        var (admission, bed) = (NewAdmission(), NewBed());
        admission.Admit(bed, Now);
        Assert.Equal(AdmissionStatus.Admitted, admission.Status);
        Assert.Equal(BedStatus.Occupied, bed.Status);
        Assert.Equal(1, admission.CurrentAssignment!.BedId);
    }

    [Fact]
    public void Transfer_closes_the_old_stay_and_cleans_the_old_bed()
    {
        var (admission, a, b) = (NewAdmission(), NewBed(1), NewBed(2));
        admission.Admit(a, Now);
        admission.Transfer(b, a, Now.AddHours(5));
        Assert.Equal(BedStatus.Cleaning, a.Status);
        Assert.Equal(BedStatus.Occupied, b.Status);
        Assert.Equal(2, admission.Assignments.Count);
        Assert.Equal(Now.AddHours(5), admission.Assignments[0].ToAt);
        Assert.Equal(2, admission.CurrentAssignment!.BedId);
    }

    [Fact]
    public void Discharge_needs_a_summary_and_releases_the_bed()
    {
        var (admission, bed) = (NewAdmission(), NewBed());
        admission.Admit(bed, Now);
        Assert.Throws<InvalidTransitionException>(() => admission.Discharge(bed, " ", Now));
        admission.Discharge(bed, "Recovered", Now.AddDays(2));
        Assert.Equal(AdmissionStatus.Discharged, admission.Status);
        Assert.Equal(BedStatus.Cleaning, bed.Status);
        Assert.Null(admission.CurrentAssignment);
    }

    [Fact]
    public void Illegal_moves_are_rejected_and_change_nothing()
    {
        var (admission, bed) = (NewAdmission(), NewBed());
        Assert.Throws<InvalidTransitionException>(() => admission.Discharge(bed, "x", Now));      // never admitted
        Assert.Throws<InvalidTransitionException>(() => admission.Transfer(NewBed(2), bed, Now)); // never admitted
        Assert.Equal(BedStatus.Available, bed.Status);

        admission.Admit(bed, Now);
        Assert.Throws<InvalidTransitionException>(() => admission.Admit(NewBed(2), Now));         // already admitted
        Assert.Throws<InvalidTransitionException>(() => admission.Cancel());
        Assert.Throws<InvalidTransitionException>(() => NewAdmission().Admit(bed, Now));          // bed already occupied
        Assert.Throws<InvalidTransitionException>(() => NewAdmission(branch: 2).Admit(NewBed(3), Now)); // wrong branch
    }

    [Fact]
    public void Cancelled_and_discharged_admissions_are_final()
    {
        var cancelled = NewAdmission();
        cancelled.Cancel();
        Assert.Throws<InvalidTransitionException>(() => cancelled.Admit(NewBed(), Now));

        var (done, bed) = (NewAdmission(), NewBed(5));
        done.Admit(bed, Now);
        done.Discharge(bed, "ok", Now.AddDays(1));
        Assert.Throws<InvalidTransitionException>(() => done.Admit(NewBed(6), Now));
        Assert.Throws<InvalidTransitionException>(() => done.Discharge(bed, "again", Now));
    }

    [Fact]
    public void Staff_can_only_make_the_allowed_bed_status_changes()
    {
        var bed = NewBed();
        Assert.Throws<InvalidTransitionException>(() => bed.SetStatus(BedStatus.Available)); // already available
        bed.SetStatus(BedStatus.Maintenance);
        bed.SetStatus(BedStatus.Available);
        bed.Occupy();
        Assert.Throws<InvalidTransitionException>(() => bed.SetStatus(BedStatus.Maintenance)); // occupied
        Assert.Throws<InvalidTransitionException>(() => bed.SetStatus(BedStatus.Occupied));
    }
}

[Collection(ApiCollection.Name)]
public class IpdTests(ApiFixture api)
{
    private static string Unique() => Guid.NewGuid().ToString("N")[..8];

    /// <summary>A fresh ward with the given number of beds. Returns the ward and bed ids.</summary>
    private async Task<(int WardId, int[] BedIds)> NewWardAsync(int beds)
    {
        var admin = await api.LoginAdminAsync();
        var service = (await admin.GetFromJsonAsync<ServiceDto[]>("/api/services?category=Bed", ApiFixture.Json))!.First();
        var ward = await admin.PostAsJsonAsync("/api/ipd/wards", new WardInput("Ward " + Unique(), WardType.General), ApiFixture.Json);
        Assert.Equal(HttpStatusCode.Created, ward.StatusCode);
        var wardId = (await ward.Content.ReadFromJsonAsync<WardDto>(ApiFixture.Json))!.Id;
        var ids = new List<int>();
        for (var i = 1; i <= beds; i++)
        {
            var response = await admin.PostAsJsonAsync($"/api/ipd/wards/{wardId}/beds", new BedInput("B" + i, service.Id), ApiFixture.Json);
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            ids.Add((await response.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>(ApiFixture.Json)).GetProperty("id").GetInt32());
        }
        return (wardId, [.. ids]);
    }

    private async Task<HttpClient> NurseAsync() => await api.LoginAsync(await api.CreateUserAsync(Roles.Nurse, await api.MainBranchIdAsync()));
    private async Task<HttpClient> DoctorAsync() => await api.LoginAsync((await api.CreateDoctorAsync()).Email);

    private static async Task<AdmissionDto> Requested(HttpClient doctor, long patientId)
    {
        var response = await doctor.PostAsJsonAsync("/api/admissions", new RequestAdmissionRequest(patientId, "Pneumonia"), ApiFixture.Json);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<AdmissionDto>(ApiFixture.Json))!;
    }

    private static Task<HttpResponseMessage> Admit(HttpClient client, long admissionId, int bedId) =>
        client.PostAsJsonAsync($"/api/admissions/{admissionId}/admit", new BedRequest(bedId), ApiFixture.Json);

    private static async Task<BoardWard> WardOnBoard(HttpClient client, int wardId) =>
        (await client.GetFromJsonAsync<BoardDto>("/api/ipd/board", ApiFixture.Json))!.Wards.Single(w => w.Id == wardId);

    [Fact]
    public async Task A_patient_is_requested_admitted_moved_and_discharged()
    {
        var (wardId, beds) = await NewWardAsync(2);
        var (doctor, nurse) = (await DoctorAsync(), await NurseAsync());
        var patientId = await api.RegisterPatientAsync();

        var admission = await Requested(doctor, patientId);
        Assert.Equal(AdmissionStatus.Requested, admission.Status);

        var admitted = (await (await Admit(nurse, admission.Id, beds[0])).Content.ReadFromJsonAsync<AdmissionDto>(ApiFixture.Json))!;
        Assert.Equal(AdmissionStatus.Admitted, admitted.Status);
        Assert.Equal(beds[0], admitted.Bed!.BedId);
        var board = await WardOnBoard(nurse, wardId);
        Assert.Equal(BedStatus.Occupied, board.Beds[0].Status);
        Assert.Equal(admitted.PatientName, board.Beds[0].PatientName);

        var moved = await nurse.PostAsJsonAsync($"/api/admissions/{admission.Id}/transfer", new BedRequest(beds[1]), ApiFixture.Json);
        Assert.Equal(HttpStatusCode.OK, moved.StatusCode);
        board = await WardOnBoard(nurse, wardId);
        Assert.Equal([BedStatus.Cleaning, BedStatus.Occupied], board.Beds.Select(b => b.Status));

        var clean = await nurse.PostAsJsonAsync($"/api/ipd/beds/{beds[0]}/status", new BedStatusRequest(BedStatus.Available, board.Beds[0].RowVersion), ApiFixture.Json);
        Assert.Equal(HttpStatusCode.NoContent, clean.StatusCode);

        var discharged = await doctor.PostAsJsonAsync($"/api/admissions/{admission.Id}/discharge", new DischargeRequest("Recovered, follow up in a week"), ApiFixture.Json);
        Assert.Equal(HttpStatusCode.OK, discharged.StatusCode);
        var final = (await discharged.Content.ReadFromJsonAsync<AdmissionDto>(ApiFixture.Json))!;
        Assert.Equal(AdmissionStatus.Discharged, final.Status);
        Assert.Null(final.Bed);
        Assert.Equal([BedStatus.Available, BedStatus.Cleaning], (await WardOnBoard(nurse, wardId)).Beds.Select(b => b.Status));
    }

    [Fact]
    public async Task Invalid_transitions_are_conflicts()
    {
        var (_, beds) = await NewWardAsync(2);
        var (doctor, nurse) = (await DoctorAsync(), await NurseAsync());
        var admission = await Requested(doctor, await api.RegisterPatientAsync());

        Assert.Equal(HttpStatusCode.Conflict, (await doctor.PostAsJsonAsync($"/api/admissions/{admission.Id}/discharge", new DischargeRequest("x"), ApiFixture.Json)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await nurse.PostAsJsonAsync($"/api/admissions/{admission.Id}/transfer", new BedRequest(beds[1]), ApiFixture.Json)).StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await Admit(nurse, admission.Id, beds[0])).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Admit(nurse, admission.Id, beds[1])).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await doctor.PostAsync($"/api/admissions/{admission.Id}/cancel", null)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await doctor.PostAsJsonAsync($"/api/admissions/{admission.Id}/discharge", new DischargeRequest(""), ApiFixture.Json)).StatusCode);
    }

    [Fact]
    public async Task A_request_can_be_cancelled_and_the_patient_can_be_requested_again()
    {
        var doctor = await DoctorAsync();
        var patientId = await api.RegisterPatientAsync();
        var first = await Requested(doctor, patientId);

        Assert.Equal(HttpStatusCode.Conflict, (await doctor.PostAsJsonAsync("/api/admissions", new RequestAdmissionRequest(patientId, null), ApiFixture.Json)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await doctor.PostAsync($"/api/admissions/{first.Id}/cancel", null)).StatusCode);
        await Requested(doctor, patientId);
    }

    [Fact]
    public async Task One_bed_holds_one_patient_even_under_a_race()
    {
        var (_, beds) = await NewWardAsync(1);
        var (doctor, nurse) = (await DoctorAsync(), await NurseAsync());
        var admissions = new List<AdmissionDto>();
        for (var i = 0; i < 6; i++) admissions.Add(await Requested(doctor, await api.RegisterPatientAsync()));

        var responses = await Task.WhenAll(admissions.Select(a => Admit(nurse, a.Id, beds[0])));

        Assert.Equal(1, responses.Count(r => r.StatusCode == HttpStatusCode.OK));
        Assert.Equal(5, responses.Count(r => r.StatusCode == HttpStatusCode.Conflict));
    }

    [Fact]
    public async Task Bed_status_changes_follow_the_rules()
    {
        var (wardId, beds) = await NewWardAsync(1);
        var (doctor, nurse) = (await DoctorAsync(), await NurseAsync());
        async Task<HttpResponseMessage> Set(BedStatus status) =>
            await nurse.PostAsJsonAsync($"/api/ipd/beds/{beds[0]}/status", new BedStatusRequest(status, (await WardOnBoard(nurse, wardId)).Beds[0].RowVersion), ApiFixture.Json);

        Assert.Equal(HttpStatusCode.Conflict, (await Set(BedStatus.Occupied)).StatusCode);   // never by hand
        Assert.Equal(HttpStatusCode.Conflict, (await Set(BedStatus.Available)).StatusCode);  // already available
        Assert.Equal(HttpStatusCode.NoContent, (await Set(BedStatus.Maintenance)).StatusCode);

        var admission = await Requested(doctor, await api.RegisterPatientAsync());
        Assert.Equal(HttpStatusCode.Conflict, (await Admit(nurse, admission.Id, beds[0])).StatusCode); // under maintenance
        Assert.Equal(HttpStatusCode.NoContent, (await Set(BedStatus.Available)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Admit(nurse, admission.Id, beds[0])).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Set(BedStatus.Maintenance)).StatusCode);  // occupied
    }

    [Fact]
    public async Task Roles_are_enforced()
    {
        var (_, beds) = await NewWardAsync(2);
        var (doctor, nurse) = (await DoctorAsync(), await NurseAsync());
        var receptionist = await api.LoginAsync(await api.CreateUserAsync(Roles.Receptionist, await api.MainBranchIdAsync()));
        var admission = await Requested(doctor, await api.RegisterPatientAsync());

        Assert.Equal(HttpStatusCode.Forbidden, (await nurse.PostAsJsonAsync("/api/admissions", new RequestAdmissionRequest(1, null), ApiFixture.Json)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Admit(doctor, admission.Id, beds[0])).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Admit(receptionist, admission.Id, beds[0])).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await receptionist.PostAsJsonAsync($"/api/admissions/{admission.Id}/transfer", new BedRequest(beds[1]), ApiFixture.Json)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await nurse.PostAsJsonAsync($"/api/admissions/{admission.Id}/discharge", new DischargeRequest("x"), ApiFixture.Json)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await nurse.PostAsJsonAsync("/api/ipd/wards", new WardInput("Nope", WardType.ICU), ApiFixture.Json)).StatusCode);
    }

    [Fact]
    public async Task Another_branch_sees_nothing_of_this_one()
    {
        var (wardId, beds) = await NewWardAsync(1);
        var (doctor, nurse) = (await DoctorAsync(), await NurseAsync());
        var admission = await Requested(doctor, await api.RegisterPatientAsync());
        await Admit(nurse, admission.Id, beds[0]);

        var other = await api.CreateBranchAsync("IP" + Unique());
        var outsider = await api.LoginAsync(await api.CreateUserAsync(Roles.Nurse, other));
        var board = await outsider.GetFromJsonAsync<BoardDto>("/api/ipd/board", ApiFixture.Json);
        Assert.DoesNotContain(board!.Wards, w => w.Id == wardId);
        Assert.Equal(HttpStatusCode.NotFound, (await outsider.GetAsync($"/api/admissions/{admission.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Admit(outsider, admission.Id, beds[0])).StatusCode);
    }

    [Fact]
    public async Task Ward_and_bed_setup_is_validated()
    {
        var admin = await api.LoginAdminAsync();
        var (wardId, _) = await NewWardAsync(1);
        var wards = await admin.GetFromJsonAsync<WardDto[]>("/api/ipd/wards", ApiFixture.Json);
        var name = wards!.Single(w => w.Id == wardId).Name;

        Assert.Equal(HttpStatusCode.Conflict, (await admin.PostAsJsonAsync("/api/ipd/wards", new WardInput(name, WardType.ICU), ApiFixture.Json)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PostAsJsonAsync($"/api/ipd/wards/{wardId}/beds", new BedInput("B1", (await BedService(admin)).Id), ApiFixture.Json)).StatusCode);

        var consultation = (await admin.GetFromJsonAsync<ServiceDto[]>("/api/services?category=Consultation", ApiFixture.Json))!.First();
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync($"/api/ipd/wards/{wardId}/beds", new BedInput("B9", consultation.Id), ApiFixture.Json)).StatusCode);
    }

    private static async Task<ServiceDto> BedService(HttpClient admin) =>
        (await admin.GetFromJsonAsync<ServiceDto[]>("/api/services?category=Bed", ApiFixture.Json))!.First();

    [Fact]
    public async Task The_board_summary_counts_beds_by_status()
    {
        var (_, beds) = await NewWardAsync(2);
        var (doctor, nurse) = (await DoctorAsync(), await NurseAsync());
        var before = (await nurse.GetFromJsonAsync<BoardDto>("/api/ipd/board", ApiFixture.Json))!.Summary;
        await Admit(nurse, (await Requested(doctor, await api.RegisterPatientAsync())).Id, beds[0]);
        var after = (await nurse.GetFromJsonAsync<BoardDto>("/api/ipd/board", ApiFixture.Json))!.Summary;

        Assert.Equal(before.Occupied + 1, after.Occupied);
        Assert.Equal(before.Available - 1, after.Available);
        Assert.Equal(before.Total, after.Total);
    }
}
