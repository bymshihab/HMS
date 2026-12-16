using System.Net;
using System.Net.Http.Json;
using Hms.Api.Common;
using Hms.Api.Opd;
using Xunit;

namespace Hms.Tests;

[Collection(ApiCollection.Name)]
public class ConsultationTests(ApiFixture api)
{
    private static ConsultationInput Findings(string? diagnosis = "Hypertension", PrescriptionInput? rx = null) => new(
        Complaint: "Headache", BpSystolic: 150, BpDiastolic: 95, PulseBpm: 80, TemperatureC: 37.2m, Spo2Percent: 98,
        WeightKg: 70m, HeightCm: 172m, Diagnosis: diagnosis, IcdCode: "I10", Notes: null, Prescription: rx);

    private async Task<int> NewMedicineAsync(string? name = null)
    {
        var admin = await api.LoginAdminAsync();
        var response = await admin.PostAsJsonAsync("/api/medicines",
            new MedicineInput(name ?? "Med" + Guid.NewGuid().ToString("N")[..8], null, "tablet", "10mg"), ApiFixture.Json);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<MedicineDto>(ApiFixture.Json))!.Id;
    }

    private static PrescriptionInput Rx(params int[] medicineIds) =>
        new("Rest and fluids", [.. medicineIds.Select(id => new PrescriptionItemInput(id, "1 tablet", "twice daily", 5, "After food"))]);

    private static async Task<ConsultationDto> Start(HttpClient doctor, long appointmentId)
    {
        var response = await doctor.PostAsJsonAsync("/api/consultations", new StartConsultationRequest(appointmentId), ApiFixture.Json);
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<ConsultationDto>(ApiFixture.Json))!;
    }

    [Fact]
    public async Task A_visit_goes_from_check_in_to_a_completed_record()
    {
        var (doctorId, email) = await api.CreateDoctorAsync();
        var (appointmentId, patientId) = await api.CheckedInAppointmentAsync(doctorId);
        var doctor = await api.LoginAsync(email);
        var medicine = await NewMedicineAsync();

        var started = await Start(doctor, appointmentId);
        Assert.Equal("Chest pain", started.Consultation.Complaint); // carried over from the booking
        Assert.Equal(started.Id, (await Start(doctor, appointmentId)).Id); // starting again resumes

        var saved = await doctor.PutAsJsonAsync($"/api/consultations/{started.Id}", new UpdateConsultationRequest(Findings(rx: Rx(medicine)), started.RowVersion), ApiFixture.Json);
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        var draft = (await saved.Content.ReadFromJsonAsync<ConsultationDto>(ApiFixture.Json))!;
        Assert.Equal("Hypertension", draft.Consultation.Diagnosis);
        Assert.Single(draft.Prescription!.Items);
        Assert.Equal(patientId, draft.Patient.Id);

        var done = await doctor.PostAsync($"/api/consultations/{started.Id}/complete", null);
        Assert.Equal(HttpStatusCode.OK, done.StatusCode);
        Assert.NotNull((await done.Content.ReadFromJsonAsync<ConsultationDto>(ApiFixture.Json))!.CompletedAt);

        var appointment = await doctor.GetFromJsonAsync<AppointmentDto>($"/api/appointments/{appointmentId}", ApiFixture.Json);
        Assert.Equal(AppointmentStatus.Completed, appointment!.Status);

        var locked = await doctor.PutAsJsonAsync($"/api/consultations/{started.Id}", new UpdateConsultationRequest(Findings("Changed"), draft.RowVersion), ApiFixture.Json);
        Assert.Equal(HttpStatusCode.Conflict, locked.StatusCode);
    }

    [Fact]
    public async Task The_prescription_can_be_rewritten_while_the_visit_is_open()
    {
        var (doctorId, email) = await api.CreateDoctorAsync();
        var (appointmentId, _) = await api.CheckedInAppointmentAsync(doctorId);
        var doctor = await api.LoginAsync(email);
        var (a, b, c) = (await NewMedicineAsync(), await NewMedicineAsync(), await NewMedicineAsync());
        var started = await Start(doctor, appointmentId);

        var first = await (await doctor.PutAsJsonAsync($"/api/consultations/{started.Id}", new UpdateConsultationRequest(Findings(rx: Rx(a, b)), started.RowVersion), ApiFixture.Json))
            .Content.ReadFromJsonAsync<ConsultationDto>(ApiFixture.Json);
        var second = await doctor.PutAsJsonAsync($"/api/consultations/{started.Id}", new UpdateConsultationRequest(Findings(rx: Rx(c)), first!.RowVersion), ApiFixture.Json);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        var rewritten = (await second.Content.ReadFromJsonAsync<ConsultationDto>(ApiFixture.Json))!;
        Assert.Equal([c], rewritten.Prescription!.Items.Select(i => i.MedicineId));

        var cleared = await (await doctor.PutAsJsonAsync($"/api/consultations/{started.Id}", new UpdateConsultationRequest(Findings(), rewritten.RowVersion), ApiFixture.Json))
            .Content.ReadFromJsonAsync<ConsultationDto>(ApiFixture.Json);
        Assert.Null(cleared!.Prescription);
    }

    [Fact]
    public async Task Only_a_checked_in_appointment_can_be_started_and_only_by_its_doctor()
    {
        var (doctorId, email) = await api.CreateDoctorAsync();
        var (notCheckedIn, _) = await api.CheckedInAppointmentAsync(doctorId, checkIn: false);
        var doctor = await api.LoginAsync(email);
        Assert.Equal(HttpStatusCode.Conflict,
            (await doctor.PostAsJsonAsync("/api/consultations", new StartConsultationRequest(notCheckedIn), ApiFixture.Json)).StatusCode);

        var (otherDoctorId, _) = await api.CreateDoctorAsync();
        var (theirs, _) = await api.CheckedInAppointmentAsync(otherDoctorId);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await doctor.PostAsJsonAsync("/api/consultations", new StartConsultationRequest(theirs), ApiFixture.Json)).StatusCode);
    }

    [Fact]
    public async Task Another_doctor_cannot_change_the_record()
    {
        var (doctorId, email) = await api.CreateDoctorAsync();
        var (appointmentId, _) = await api.CheckedInAppointmentAsync(doctorId);
        var started = await Start(await api.LoginAsync(email), appointmentId);

        var (_, otherEmail) = await api.CreateDoctorAsync();
        var other = await api.LoginAsync(otherEmail);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await other.PutAsJsonAsync($"/api/consultations/{started.Id}", new UpdateConsultationRequest(Findings(), started.RowVersion), ApiFixture.Json)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await other.PostAsync($"/api/consultations/{started.Id}/complete", null)).StatusCode);
    }

    [Fact]
    public async Task Completing_needs_a_diagnosis()
    {
        var (doctorId, email) = await api.CreateDoctorAsync();
        var (appointmentId, _) = await api.CheckedInAppointmentAsync(doctorId);
        var doctor = await api.LoginAsync(email);
        var started = await Start(doctor, appointmentId);
        Assert.Equal(HttpStatusCode.Conflict, (await doctor.PostAsync($"/api/consultations/{started.Id}/complete", null)).StatusCode);
    }

    [Fact]
    public async Task Bad_input_is_rejected()
    {
        var (doctorId, email) = await api.CreateDoctorAsync();
        var (appointmentId, _) = await api.CheckedInAppointmentAsync(doctorId);
        var doctor = await api.LoginAsync(email);
        var started = await Start(doctor, appointmentId);

        var hot = Findings() with { TemperatureC = 60m };
        Assert.Equal(HttpStatusCode.BadRequest, (await doctor.PutAsJsonAsync($"/api/consultations/{started.Id}", new UpdateConsultationRequest(hot, started.RowVersion), ApiFixture.Json)).StatusCode);

        var unknown = Findings(rx: Rx(999999));
        Assert.Equal(HttpStatusCode.BadRequest, (await doctor.PutAsJsonAsync($"/api/consultations/{started.Id}", new UpdateConsultationRequest(unknown, started.RowVersion), ApiFixture.Json)).StatusCode);
    }

    [Fact]
    public async Task A_stale_version_is_a_conflict()
    {
        var (doctorId, email) = await api.CreateDoctorAsync();
        var (appointmentId, _) = await api.CheckedInAppointmentAsync(doctorId);
        var doctor = await api.LoginAsync(email);
        var started = await Start(doctor, appointmentId);

        Assert.Equal(HttpStatusCode.OK, (await doctor.PutAsJsonAsync($"/api/consultations/{started.Id}", new UpdateConsultationRequest(Findings(), started.RowVersion), ApiFixture.Json)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await doctor.PutAsJsonAsync($"/api/consultations/{started.Id}", new UpdateConsultationRequest(Findings("Other"), started.RowVersion), ApiFixture.Json)).StatusCode);
    }

    [Fact]
    public async Task Reading_is_limited_to_clinical_roles_and_is_audited()
    {
        var (doctorId, email) = await api.CreateDoctorAsync();
        var (appointmentId, _) = await api.CheckedInAppointmentAsync(doctorId);
        var started = await Start(await api.LoginAsync(email), appointmentId);
        var main = await api.MainBranchIdAsync();

        var nurse = await api.LoginAsync(await api.CreateUserAsync(Roles.Nurse, main));
        Assert.Equal(HttpStatusCode.OK, (await nurse.GetAsync($"/api/consultations/{started.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await nurse.PutAsJsonAsync($"/api/consultations/{started.Id}", new UpdateConsultationRequest(Findings(), started.RowVersion), ApiFixture.Json)).StatusCode);

        var receptionist = await api.LoginAsync(await api.CreateUserAsync(Roles.Receptionist, main));
        Assert.Equal(HttpStatusCode.Forbidden, (await receptionist.GetAsync($"/api/consultations/{started.Id}")).StatusCode);

        var id = started.Id.ToString();
        var views = await api.QueryDbAsync(db => Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.CountAsync(
            db.AuditLogs.Where(a => a.EntityName == "Consultation" && a.EntityId == id && a.Action == Hms.Api.Core.AuditAction.View)));
        Assert.Equal(1, views);
    }

    [Fact]
    public async Task The_medicine_catalog_is_searchable_unique_and_admin_managed()
    {
        var admin = await api.LoginAdminAsync();
        var name = "Zyx" + Guid.NewGuid().ToString("N")[..6];
        var created = await admin.PostAsJsonAsync("/api/medicines", new MedicineInput(name, "generic", "tablet", "5mg"), ApiFixture.Json);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PostAsJsonAsync("/api/medicines", new MedicineInput(name, null, "tablet", "5mg"), ApiFixture.Json)).StatusCode);

        var (_, email) = await api.CreateDoctorAsync();
        var doctor = await api.LoginAsync(email);
        var found = await doctor.GetFromJsonAsync<MedicineDto[]>($"/api/medicines?q={name[..5]}", ApiFixture.Json);
        Assert.Contains(found!, m => m.Name == name);
        Assert.Equal(HttpStatusCode.Forbidden, (await doctor.PostAsJsonAsync("/api/medicines", new MedicineInput("X", null, null, null), ApiFixture.Json)).StatusCode);

        var medicine = (await created.Content.ReadFromJsonAsync<MedicineDto>(ApiFixture.Json))!;
        await admin.PutAsJsonAsync($"/api/medicines/{medicine.Id}", new MedicineInput(name, "generic", "tablet", "5mg", IsActive: false), ApiFixture.Json);
        Assert.DoesNotContain(await doctor.GetFromJsonAsync<MedicineDto[]>($"/api/medicines?q={name[..5]}", ApiFixture.Json) ?? [], m => m.Name == name);
    }
}
