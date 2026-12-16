using System.Net;
using System.Net.Http.Json;
using Hms.Api.Common;
using Hms.Api.Opd;
using Xunit;

namespace Hms.Tests;

[Collection(ApiCollection.Name)]
public class AppointmentTests(ApiFixture api)
{
    private static DateTime Slot(int index) => ApiFixture.NextMonday().ToDateTime(new TimeOnly(9, 0)).AddMinutes(20 * index);

    private async Task<HttpClient> ReceptionistAsync() =>
        await api.LoginAsync(await api.CreateUserAsync(Roles.Receptionist, await api.MainBranchIdAsync()));

    private static async Task<AppointmentDto> Book(HttpClient client, long patientId, int doctorId, DateTime at)
    {
        var response = await client.PostAsJsonAsync("/api/appointments", new BookAppointmentRequest(patientId, doctorId, at, "Checkup"), ApiFixture.Json);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<AppointmentDto>(ApiFixture.Json))!;
    }

    private static Task<HttpResponseMessage> TryBook(HttpClient client, long patientId, int doctorId, DateTime at) =>
        client.PostAsJsonAsync("/api/appointments", new BookAppointmentRequest(patientId, doctorId, at, null), ApiFixture.Json);

    [Fact]
    public async Task Slots_follow_the_schedule_and_show_what_is_taken()
    {
        var (doctorId, _) = await api.CreateDoctorAsync();
        var client = await ReceptionistAsync();
        var patient = await api.RegisterPatientAsync();
        var date = ApiFixture.NextMonday();

        var before = await client.GetFromJsonAsync<SlotDto[]>($"/api/appointments/slots?doctorId={doctorId}&date={date:yyyy-MM-dd}", ApiFixture.Json);
        Assert.Equal(9, before!.Length);
        Assert.All(before, s => Assert.True(s.IsFree));

        await Book(client, patient, doctorId, Slot(2));
        var after = await client.GetFromJsonAsync<SlotDto[]>($"/api/appointments/slots?doctorId={doctorId}&date={date:yyyy-MM-dd}", ApiFixture.Json);
        Assert.False(after![2].IsFree);
        Assert.Equal(8, after.Count(s => s.IsFree));

        var tuesday = await client.GetFromJsonAsync<SlotDto[]>($"/api/appointments/slots?doctorId={doctorId}&date={date.AddDays(1):yyyy-MM-dd}", ApiFixture.Json);
        Assert.Empty(tuesday!);
    }

    [Fact]
    public async Task Only_real_future_slots_can_be_booked()
    {
        var (doctorId, _) = await api.CreateDoctorAsync();
        var client = await ReceptionistAsync();
        var patient = await api.RegisterPatientAsync();

        Assert.Equal(HttpStatusCode.BadRequest, (await TryBook(client, patient, doctorId, Slot(0).AddMinutes(5))).StatusCode); // off the grid
        Assert.Equal(HttpStatusCode.BadRequest, (await TryBook(client, patient, doctorId, Slot(9))).StatusCode);               // after the window
        Assert.Equal(HttpStatusCode.BadRequest, (await TryBook(client, patient, doctorId, Slot(0).AddDays(1))).StatusCode);    // no Tuesday hours
        Assert.Equal(HttpStatusCode.BadRequest, (await TryBook(client, patient, doctorId, Slot(0).AddDays(-14))).StatusCode);  // the past
        Assert.Equal(HttpStatusCode.BadRequest, (await TryBook(client, patient, 999999, Slot(0))).StatusCode);                 // unknown doctor
        Assert.Equal(HttpStatusCode.BadRequest, (await TryBook(client, 999999, doctorId, Slot(0))).StatusCode);                // unknown patient
    }

    [Fact]
    public async Task A_taken_slot_is_a_conflict_until_the_appointment_is_cancelled()
    {
        var (doctorId, _) = await api.CreateDoctorAsync();
        var client = await ReceptionistAsync();
        var first = await Book(client, await api.RegisterPatientAsync(), doctorId, Slot(1));

        Assert.Equal(HttpStatusCode.Conflict, (await TryBook(client, await api.RegisterPatientAsync(), doctorId, Slot(1))).StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync($"/api/appointments/{first.Id}/cancel", new CancelRequest("Patient called"), ApiFixture.Json)).StatusCode);
        await Book(client, await api.RegisterPatientAsync(), doctorId, Slot(1));
    }

    [Fact]
    public async Task Parallel_bookings_of_one_slot_produce_exactly_one_appointment()
    {
        var (doctorId, _) = await api.CreateDoctorAsync();
        var client = await ReceptionistAsync();
        var patients = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => api.RegisterPatientAsync()));

        var responses = await Task.WhenAll(patients.Select(p => TryBook(client, p, doctorId, Slot(3))));

        Assert.Equal(1, responses.Count(r => r.StatusCode == HttpStatusCode.Created));
        Assert.Equal(7, responses.Count(r => r.StatusCode == HttpStatusCode.Conflict));
    }

    [Fact]
    public async Task One_patient_may_have_several_appointments_in_a_day()
    {
        var (doctorId, _) = await api.CreateDoctorAsync();
        var client = await ReceptionistAsync();
        var patient = await api.RegisterPatientAsync();
        await Book(client, patient, doctorId, Slot(0));
        await Book(client, patient, doctorId, Slot(4));
    }

    [Fact]
    public async Task Rescheduling_moves_the_appointment_and_respects_taken_slots()
    {
        var (doctorId, _) = await api.CreateDoctorAsync();
        var client = await ReceptionistAsync();
        var a = await Book(client, await api.RegisterPatientAsync(), doctorId, Slot(0));
        await Book(client, await api.RegisterPatientAsync(), doctorId, Slot(1));

        var clash = await client.PutAsJsonAsync($"/api/appointments/{a.Id}/reschedule", new RescheduleRequest(Slot(1), a.RowVersion), ApiFixture.Json);
        Assert.Equal(HttpStatusCode.Conflict, clash.StatusCode);

        var moved = await client.PutAsJsonAsync($"/api/appointments/{a.Id}/reschedule", new RescheduleRequest(Slot(5), a.RowVersion), ApiFixture.Json);
        Assert.Equal(HttpStatusCode.OK, moved.StatusCode);
        Assert.Equal(Slot(5), (await moved.Content.ReadFromJsonAsync<AppointmentDto>(ApiFixture.Json))!.StartAt);
    }

    [Fact]
    public async Task Status_changes_follow_the_lifecycle()
    {
        var (doctorId, _) = await api.CreateDoctorAsync();
        var client = await ReceptionistAsync();
        var a = await Book(client, await api.RegisterPatientAsync(), doctorId, Slot(0));

        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync($"/api/appointments/{a.Id}/check-in", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsync($"/api/appointments/{a.Id}/check-in", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsync($"/api/appointments/{a.Id}/no-show", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PutAsJsonAsync($"/api/appointments/{a.Id}/reschedule", new RescheduleRequest(Slot(2), a.RowVersion), ApiFixture.Json)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync($"/api/appointments/{a.Id}/cancel", new CancelRequest("Left"), ApiFixture.Json)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync($"/api/appointments/{a.Id}/cancel", new CancelRequest("Again"), ApiFixture.Json)).StatusCode);
    }

    [Fact]
    public async Task The_queue_is_ordered_and_doctors_see_only_their_own()
    {
        var (doctorId, doctorEmail) = await api.CreateDoctorAsync();
        var (otherDoctorId, _) = await api.CreateDoctorAsync();
        var client = await ReceptionistAsync();
        await Book(client, await api.RegisterPatientAsync(), doctorId, Slot(4));
        await Book(client, await api.RegisterPatientAsync(), doctorId, Slot(1));
        await Book(client, await api.RegisterPatientAsync(), otherDoctorId, Slot(2));
        var date = ApiFixture.NextMonday().ToString("yyyy-MM-dd");

        var asReceptionist = await client.GetFromJsonAsync<AppointmentDto[]>($"/api/appointments/queue?doctorId={doctorId}&date={date}", ApiFixture.Json);
        Assert.Equal([Slot(1), Slot(4)], asReceptionist!.Select(a => a.StartAt));

        var doctor = await api.LoginAsync(doctorEmail);
        // Asking for another doctor's queue still returns the caller's own.
        var asDoctor = await doctor.GetFromJsonAsync<AppointmentDto[]>($"/api/appointments/queue?doctorId={otherDoctorId}&date={date}", ApiFixture.Json);
        Assert.All(asDoctor!, a => Assert.Equal(doctorId, a.DoctorId));
        Assert.Equal(2, asDoctor!.Length);
        Assert.Equal(HttpStatusCode.Forbidden, (await doctor.PostAsJsonAsync("/api/appointments",
            new BookAppointmentRequest(1, doctorId, Slot(6), null), ApiFixture.Json)).StatusCode);
    }

    [Fact]
    public async Task Appointments_of_another_branch_are_invisible()
    {
        var (doctorId, _) = await api.CreateDoctorAsync();
        var client = await ReceptionistAsync();
        var a = await Book(client, await api.RegisterPatientAsync(), doctorId, Slot(0));

        var otherBranch = await api.CreateBranchAsync("AP" + Guid.NewGuid().ToString("N")[..8]);
        var outsider = await api.LoginAsync(await api.CreateUserAsync(Roles.Receptionist, otherBranch));
        Assert.Equal(HttpStatusCode.NotFound, (await outsider.GetAsync($"/api/appointments/{a.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await outsider.PostAsync($"/api/appointments/{a.Id}/check-in", null)).StatusCode);
    }
}
