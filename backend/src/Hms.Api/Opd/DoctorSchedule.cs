using Hms.Api.Common;
using Hms.Api.Core;

namespace Hms.Api.Opd;

/// <summary>One weekly working window of a doctor, cut into slots of SlotMinutes. Times are hospital wall-clock time.</summary>
public class DoctorSchedule : IAudited, IBranchOwned
{
    public int Id { get; set; }
    public int DoctorId { get; set; }
    public int BranchId { get; set; }
    public DayOfWeek DayOfWeek { get; set; }
    public TimeOnly StartTime { get; set; }
    public TimeOnly EndTime { get; set; }
    public short SlotMinutes { get; set; }
    public bool IsActive { get; set; } = true;
}
