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
    // Roles that book or look up appointments and doctors.
    public const string Scheduling = Admin + "," + Receptionist;
    // Roles that may read clinical records and the medicine catalog.
    public const string ClinicalRead = Admin + "," + Doctor + "," + Nurse;
    // Inpatient: who sees the wards, who admits, who transfers.
    public const string IpdRead = Admin + "," + Receptionist + "," + Doctor + "," + Nurse;
    public const string IpdAdmit = Admin + "," + Receptionist + "," + Nurse;
    public const string IpdBeds = Admin + "," + Nurse;
    public const string DoctorLookup = Admin + "," + Receptionist + "," + Doctor + "," + Nurse;
}
