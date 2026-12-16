using Hms.Api.Common;

namespace Hms.Api.Opd;

public class Medicine : IAudited
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string? GenericName { get; set; }
    public string? Form { get; set; }
    public string? Strength { get; set; }
    public bool IsActive { get; set; } = true;
}

/// <summary>The doctor's record of one visit. Editable until completed, then fixed.</summary>
public class Consultation : IAudited, IBranchOwned
{
    public long Id { get; set; }
    public int BranchId { get; set; }
    public long PatientId { get; set; }
    public int DoctorId { get; set; }
    public long? AppointmentId { get; set; }
    public DateTime ConsultedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public string? Complaint { get; set; }
    public short? BpSystolic { get; set; }
    public short? BpDiastolic { get; set; }
    public short? PulseBpm { get; set; }
    public decimal? TemperatureC { get; set; }
    public byte? Spo2Percent { get; set; }
    public decimal? WeightKg { get; set; }
    public decimal? HeightCm { get; set; }
    public string? Diagnosis { get; set; }
    public string? IcdCode { get; set; }
    public string? Notes { get; set; }
    public Guid? CreatedBy { get; set; }
    public byte[] RowVersion { get; set; } = [];

    public Prescription? Prescription { get; set; }

    public bool IsCompleted => CompletedAt is not null;

    public void EnsureEditable()
    {
        if (IsCompleted) throw new InvalidTransitionException("A completed consultation can no longer be changed.");
    }

    public void Complete(DateTime now)
    {
        EnsureEditable();
        if (string.IsNullOrWhiteSpace(Diagnosis))
            throw new InvalidTransitionException("A diagnosis is required to complete the consultation.");
        CompletedAt = now;
    }
}

public class Prescription : IAudited
{
    public long Id { get; set; }
    public DateTime IssuedAt { get; set; }
    public string? Advice { get; set; }
    public List<PrescriptionItem> Items { get; set; } = [];
}

public class PrescriptionItem : IAudited
{
    public long Id { get; set; }
    public int MedicineId { get; set; }
    public string Dosage { get; set; } = "";
    public string Frequency { get; set; } = "";
    public short DurationDays { get; set; }
    public string? Instructions { get; set; }
}
