using Hms.Api.Common;

namespace Hms.Api.Billing;

public enum ServiceCategory { Consultation, Bed, Procedure, Lab, Pharmacy, Other }

/// <summary>A priced item of the hospital-wide tariff. Beds point to the service that carries their daily charge.</summary>
public class Service : IAudited
{
    public int Id { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public ServiceCategory Category { get; set; }
    public decimal Price { get; set; }
    public bool IsActive { get; set; } = true;
}
