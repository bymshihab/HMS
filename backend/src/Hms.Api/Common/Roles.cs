namespace Hms.Api.Common;

public static class Roles
{
    public const string Admin = "Admin";
    public const string Receptionist = "Receptionist";
    public const string Doctor = "Doctor";
    public const string Nurse = "Nurse";
    public const string Billing = "Billing";
    public const string Management = "Management";

    public static readonly string[] All = [Admin, Receptionist, Doctor, Nurse, Billing, Management];

    // Roles that may look up patients.
    public const string PatientRead = Admin + "," + Receptionist + "," + Doctor + "," + Nurse + "," + Billing;
    public const string PatientWrite = Admin + "," + Receptionist;
}
