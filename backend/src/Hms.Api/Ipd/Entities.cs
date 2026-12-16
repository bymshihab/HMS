using Hms.Api.Billing;
using Hms.Api.Common;
using Hms.Api.Core;

namespace Hms.Api.Ipd;

public enum WardType { General, Private, ICU, Maternity, Pediatric, Emergency }
public enum BedStatus { Available, Occupied, Cleaning, Maintenance }
public enum AdmissionStatus { Requested, Admitted, Discharged, Cancelled }

public class Ward : IAudited, IBranchOwned
{
    public int Id { get; set; }
    public int BranchId { get; set; }
    public string Name { get; set; } = "";
    public WardType WardType { get; set; }
    public bool IsActive { get; set; } = true;
}

public class Bed : IAudited, IBranchOwned
{
    public int Id { get; set; }
    public int WardId { get; set; }
    public int BranchId { get; set; }
    public string BedNo { get; set; } = "";
    /// <summary>The service that carries this bed's daily charge.</summary>
    public int ServiceId { get; set; }
    public BedStatus Status { get; private set; } = BedStatus.Available;
    public byte[] RowVersion { get; set; } = [];

    // Available -> Occupied (admit/transfer in) -> Cleaning (discharge/transfer out) -> Available.
    // Maintenance can be entered from Available or Cleaning and left only back to Available.
    public void Occupy() => Move(BedStatus.Occupied, BedStatus.Available);
    public void Release() => Move(BedStatus.Cleaning, BedStatus.Occupied);

    /// <summary>The manual changes staff may make: never to or from Occupied.</summary>
    public void SetStatus(BedStatus to)
    {
        switch (to)
        {
            case BedStatus.Available: Move(to, BedStatus.Cleaning, BedStatus.Maintenance); break;
            case BedStatus.Maintenance: Move(to, BedStatus.Available, BedStatus.Cleaning); break;
            default: throw new InvalidTransitionException($"A bed cannot be set to {to} by hand.");
        }
    }

    private void Move(BedStatus to, params BedStatus[] allowedFrom)
    {
        if (!allowedFrom.Contains(Status))
            throw new InvalidTransitionException($"Bed {BedNo} is {Status}, so it cannot become {to}.");
        Status = to;
    }
}

public class Admission : IAudited, IBranchOwned
{
    public long Id { get; set; }
    public int BranchId { get; set; }
    public long PatientId { get; set; }
    public int AdmittingDoctorId { get; set; }
    public AdmissionStatus Status { get; private set; } = AdmissionStatus.Requested;
    public DateTime RequestedAt { get; set; }
    public DateTime? AdmittedAt { get; private set; }
    public DateTime? DischargedAt { get; private set; }
    public string? AdmissionReason { get; set; }
    public string? DischargeSummary { get; private set; }
    public Guid? CreatedBy { get; set; }
    public byte[] RowVersion { get; set; } = [];

    public List<BedAssignment> Assignments { get; set; } = [];

    public BedAssignment? CurrentAssignment => Assignments.SingleOrDefault(a => a.ToAt is null);

    // Requested -> Admitted -> Discharged; Requested -> Cancelled. A transfer is a bed change while Admitted.
    public void Admit(Bed bed, DateTime now)
    {
        Require(AdmissionStatus.Requested, "admitted");
        EnsureSameBranch(bed);
        bed.Occupy();
        Status = AdmissionStatus.Admitted;
        AdmittedAt = now;
        Assignments.Add(new BedAssignment { Bed = bed, BedId = bed.Id, FromAt = now });
    }

    public void Transfer(Bed to, Bed from, DateTime now)
    {
        Require(AdmissionStatus.Admitted, "transferred");
        EnsureSameBranch(to);
        if (to.Id == from.Id) throw new InvalidTransitionException("The patient is already in that bed.");
        to.Occupy();
        from.Release();
        CurrentAssignment!.ToAt = now;
        Assignments.Add(new BedAssignment { Bed = to, BedId = to.Id, FromAt = now });
    }

    public void Discharge(Bed current, string summary, DateTime now)
    {
        Require(AdmissionStatus.Admitted, "discharged");
        if (string.IsNullOrWhiteSpace(summary)) throw new InvalidTransitionException("A discharge summary is required.");
        current.Release();
        CurrentAssignment!.ToAt = now;
        Status = AdmissionStatus.Discharged;
        DischargedAt = now;
        DischargeSummary = summary.Trim();
    }

    public void Cancel()
    {
        Require(AdmissionStatus.Requested, "cancelled");
        Status = AdmissionStatus.Cancelled;
    }

    private void Require(AdmissionStatus expected, string verb)
    {
        if (Status != expected) throw new InvalidTransitionException($"An admission that is {Status} cannot be {verb}.");
    }

    private void EnsureSameBranch(Bed bed)
    {
        if (bed.BranchId != BranchId) throw new InvalidTransitionException("That bed belongs to another branch.");
    }
}

/// <summary>One stay in one bed. ToAt is null while the patient is still there.</summary>
public class BedAssignment : IAudited
{
    public long Id { get; set; }
    public long AdmissionId { get; set; }
    public Admission Admission { get; set; } = null!;
    public int BedId { get; set; }
    public Bed Bed { get; set; } = null!;
    public DateTime FromAt { get; set; }
    public DateTime? ToAt { get; set; }
}
