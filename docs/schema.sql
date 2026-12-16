/* HMS MVP schema, SQL Server 2022.
   Notes:
   - ASP.NET Core Identity tables (AspNetUsers, AspNetRoles, ...) are created by EF Core migrations
     with Guid keys (IdentityUser<Guid>). Columns named *UserId / CreatedBy reference AspNetUsers.Id
     logically; add FKs in the EF model, not here.
   - This script is the design reference. In the real project, express it as EF Core entities + migrations.
*/
CREATE DATABASE HmsDb;
GO
USE HmsDb;
GO

CREATE SCHEMA core;    GO   -- branches, departments, staff, audit
CREATE SCHEMA patient; GO
CREATE SCHEMA opd;     GO
CREATE SCHEMA ipd;     GO
CREATE SCHEMA billing; GO

/* ---------- Sequences for human-readable numbers ---------- */
CREATE SEQUENCE patient.MrnSeq     START WITH 100001 INCREMENT BY 1;
CREATE SEQUENCE billing.InvoiceSeq START WITH 1       INCREMENT BY 1;
GO

/* ================= CORE ================= */
CREATE TABLE core.Branch (
    Id         int IDENTITY PRIMARY KEY,
    Code       varchar(10)    NOT NULL UNIQUE,
    Name       nvarchar(150)  NOT NULL,
    Address    nvarchar(300)  NULL,
    Phone      varchar(30)    NULL,
    IsActive   bit            NOT NULL DEFAULT 1,
    CreatedAt  datetime2      NOT NULL DEFAULT SYSUTCDATETIME()
);

CREATE TABLE core.Department (
    Id        int IDENTITY PRIMARY KEY,
    BranchId  int           NOT NULL REFERENCES core.Branch(Id),
    Name      nvarchar(100) NOT NULL,
    IsActive  bit           NOT NULL DEFAULT 1,
    CONSTRAINT UQ_Department UNIQUE (BranchId, Name)
);

-- Which branches a login user may access
CREATE TABLE core.UserBranch (
    UserId    uniqueidentifier NOT NULL,         -- AspNetUsers.Id
    BranchId  int              NOT NULL REFERENCES core.Branch(Id),
    IsDefault bit              NOT NULL DEFAULT 0,
    PRIMARY KEY (UserId, BranchId)
);

CREATE TABLE core.Staff (
    Id           int IDENTITY PRIMARY KEY,
    UserId       uniqueidentifier NULL,          -- AspNetUsers.Id (null if no login)
    BranchId     int           NOT NULL REFERENCES core.Branch(Id),
    DepartmentId int           NULL REFERENCES core.Department(Id),
    EmployeeNo   varchar(30)   NOT NULL UNIQUE,
    FullName     nvarchar(150) NOT NULL,
    StaffType    varchar(20)   NOT NULL
        CHECK (StaffType IN ('Doctor','Nurse','Receptionist','Billing','Admin','Other')),
    Phone        varchar(30)   NULL,
    Email        nvarchar(200) NULL,
    IsActive     bit           NOT NULL DEFAULT 1,
    CreatedAt    datetime2     NOT NULL DEFAULT SYSUTCDATETIME(),
    IsDeleted    bit           NOT NULL DEFAULT 0,
    RowVersion   rowversion
);

CREATE UNIQUE INDEX UX_Staff_User ON core.Staff (UserId) WHERE UserId IS NOT NULL;

CREATE TABLE core.Doctor (
    Id                 int IDENTITY PRIMARY KEY,
    StaffId            int           NOT NULL UNIQUE REFERENCES core.Staff(Id),
    Specialty          nvarchar(100) NOT NULL,
    LicenseNo          varchar(50)   NOT NULL UNIQUE,
    DefaultSlotMinutes smallint      NOT NULL DEFAULT 15 CHECK (DefaultSlotMinutes BETWEEN 5 AND 120)
);

CREATE TABLE core.AuditLog (
    Id          bigint IDENTITY PRIMARY KEY,
    OccurredAt  datetime2      NOT NULL DEFAULT SYSUTCDATETIME(),
    UserId      uniqueidentifier NULL,
    BranchId    int            NULL,
    Action      varchar(20)    NOT NULL CHECK (Action IN ('View','Create','Update','Delete','Login')),
    EntityName  varchar(100)   NOT NULL,
    EntityId    varchar(50)    NULL,
    OldValues   nvarchar(max)  NULL,
    NewValues   nvarchar(max)  NULL,
    IpAddress   varchar(45)    NULL
);
CREATE INDEX IX_AuditLog_Entity ON core.AuditLog (EntityName, EntityId, OccurredAt DESC);
CREATE INDEX IX_AuditLog_User   ON core.AuditLog (UserId, OccurredAt DESC);

/* ================= PATIENT (hospital-wide) ================= */
CREATE TABLE patient.Patient (
    Id                 bigint IDENTITY PRIMARY KEY,
    Mrn                varchar(20)   NOT NULL UNIQUE,   -- app sets 'MRN' + NEXT VALUE FOR patient.MrnSeq
    FirstName          nvarchar(100) NOT NULL,
    LastName           nvarchar(100) NOT NULL,
    DateOfBirth        date          NOT NULL,
    Gender             char(1)       NOT NULL CHECK (Gender IN ('M','F','O')),
    Phone              varchar(30)   NOT NULL,
    Email              nvarchar(200) NULL,
    Address            nvarchar(300) NULL,
    NationalId         varchar(30)   NULL,
    BloodGroup         varchar(3)    NULL
        CHECK (BloodGroup IN ('A+','A-','B+','B-','AB+','AB-','O+','O-')),
    RegisteredBranchId int           NOT NULL REFERENCES core.Branch(Id),
    CreatedAt          datetime2     NOT NULL DEFAULT SYSUTCDATETIME(),
    CreatedBy          uniqueidentifier NULL,
    UpdatedAt          datetime2     NULL,
    UpdatedBy          uniqueidentifier NULL,
    IsDeleted          bit           NOT NULL DEFAULT 0,
    RowVersion         rowversion
);
CREATE INDEX IX_Patient_Name  ON patient.Patient (LastName, FirstName) WHERE IsDeleted = 0;
CREATE INDEX IX_Patient_Phone ON patient.Patient (Phone)               WHERE IsDeleted = 0;
CREATE UNIQUE INDEX UX_Patient_NationalId ON patient.Patient (NationalId)
    WHERE NationalId IS NOT NULL AND IsDeleted = 0;

CREATE TABLE patient.EmergencyContact (
    Id           bigint IDENTITY PRIMARY KEY,
    PatientId    bigint        NOT NULL REFERENCES patient.Patient(Id),
    Name         nvarchar(150) NOT NULL,
    Relationship nvarchar(50)  NOT NULL,
    Phone        varchar(30)   NOT NULL
);

CREATE TABLE patient.Allergy (
    Id        bigint IDENTITY PRIMARY KEY,
    PatientId bigint        NOT NULL REFERENCES patient.Patient(Id),
    Allergen  nvarchar(150) NOT NULL,
    Reaction  nvarchar(200) NULL,
    Severity  varchar(10)   NOT NULL CHECK (Severity IN ('Mild','Moderate','Severe'))
);

/* ================= OPD ================= */
CREATE TABLE opd.DoctorSchedule (
    Id          int IDENTITY PRIMARY KEY,
    DoctorId    int      NOT NULL REFERENCES core.Doctor(Id),
    BranchId    int      NOT NULL REFERENCES core.Branch(Id),
    DayOfWeek   tinyint  NOT NULL CHECK (DayOfWeek BETWEEN 0 AND 6),  -- 0 = Sunday
    StartTime   time(0)  NOT NULL,
    EndTime     time(0)  NOT NULL,
    SlotMinutes smallint NOT NULL CHECK (SlotMinutes BETWEEN 5 AND 120),
    IsActive    bit      NOT NULL DEFAULT 1,
    CONSTRAINT CK_Schedule_Time CHECK (EndTime > StartTime)
);

CREATE TABLE opd.Appointment (
    Id         bigint IDENTITY PRIMARY KEY,
    BranchId   int          NOT NULL REFERENCES core.Branch(Id),
    PatientId  bigint       NOT NULL REFERENCES patient.Patient(Id),
    DoctorId   int          NOT NULL REFERENCES core.Doctor(Id),
    StartAt    datetime2(0) NOT NULL,
    EndAt      datetime2(0) NOT NULL,
    Status     varchar(15)  NOT NULL DEFAULT 'Booked'
        CHECK (Status IN ('Booked','CheckedIn','InConsultation','Completed','Cancelled','NoShow')),
    Reason     nvarchar(300) NULL,
    CancelReason nvarchar(300) NULL,
    CreatedAt  datetime2    NOT NULL DEFAULT SYSUTCDATETIME(),
    CreatedBy  uniqueidentifier NULL,
    UpdatedAt  datetime2    NULL,
    UpdatedBy  uniqueidentifier NULL,
    RowVersion rowversion,
    CONSTRAINT CK_Appointment_Time CHECK (EndAt > StartAt)
);
-- Core rule: a doctor cannot have two live appointments at the same start time
CREATE UNIQUE INDEX UX_Appointment_DoctorSlot ON opd.Appointment (DoctorId, StartAt)
    WHERE Status IN ('Booked','CheckedIn','InConsultation','Completed');  -- filtered indexes do not allow NOT IN
CREATE INDEX IX_Appointment_DoctorDay ON opd.Appointment (BranchId, DoctorId, StartAt);
CREATE INDEX IX_Appointment_Patient   ON opd.Appointment (PatientId, StartAt DESC);

CREATE TABLE opd.Consultation (
    Id            bigint IDENTITY PRIMARY KEY,
    BranchId      int          NOT NULL REFERENCES core.Branch(Id),
    PatientId     bigint       NOT NULL REFERENCES patient.Patient(Id),
    DoctorId      int          NOT NULL REFERENCES core.Doctor(Id),
    AppointmentId bigint       NULL REFERENCES opd.Appointment(Id),
    ConsultedAt   datetime2    NOT NULL DEFAULT SYSUTCDATETIME(),
    CompletedAt   datetime2    NULL,          -- set when the doctor completes the visit; the record is then read-only
    Complaint     nvarchar(1000) NULL,
    BpSystolic    smallint     NULL,
    BpDiastolic   smallint     NULL,
    PulseBpm      smallint     NULL,
    TemperatureC  decimal(4,1) NULL,
    Spo2Percent   tinyint      NULL CHECK (Spo2Percent BETWEEN 0 AND 100),
    WeightKg      decimal(5,2) NULL,
    HeightCm      decimal(5,1) NULL,
    Diagnosis     nvarchar(1000) NULL,
    IcdCode       varchar(10)  NULL,
    Notes         nvarchar(max) NULL,
    CreatedBy     uniqueidentifier NULL,
    RowVersion    rowversion
);
CREATE UNIQUE INDEX UX_Consultation_Appointment ON opd.Consultation (AppointmentId) WHERE AppointmentId IS NOT NULL;
CREATE INDEX IX_Consultation_Patient ON opd.Consultation (PatientId, ConsultedAt DESC);

CREATE TABLE opd.Medicine (
    Id          int IDENTITY PRIMARY KEY,
    Name        nvarchar(150) NOT NULL,
    GenericName nvarchar(150) NULL,
    Form        varchar(30)   NULL,       -- tablet, syrup, injection...
    Strength    varchar(30)   NULL,
    IsActive    bit           NOT NULL DEFAULT 1,
    CONSTRAINT UQ_Medicine UNIQUE (Name, Strength, Form)
);

CREATE TABLE opd.Prescription (
    Id             bigint IDENTITY PRIMARY KEY,
    ConsultationId bigint    NOT NULL REFERENCES opd.Consultation(Id),
    IssuedAt       datetime2 NOT NULL DEFAULT SYSUTCDATETIME(),
    Advice         nvarchar(1000) NULL
);

CREATE UNIQUE INDEX UX_Prescription_Consultation ON opd.Prescription (ConsultationId);  -- one prescription per consultation

CREATE TABLE opd.PrescriptionItem (
    Id             bigint IDENTITY PRIMARY KEY,
    PrescriptionId bigint        NOT NULL REFERENCES opd.Prescription(Id),
    MedicineId     int           NOT NULL REFERENCES opd.Medicine(Id),
    Dosage         nvarchar(50)  NOT NULL,   -- e.g. '1 tablet'
    Frequency      nvarchar(50)  NOT NULL,   -- e.g. 'twice daily'
    DurationDays   smallint      NOT NULL CHECK (DurationDays > 0),
    Instructions   nvarchar(200) NULL
);

/* ================= BILLING catalog (needed by IPD beds) ================= */
CREATE TABLE billing.Service (
    Id        int IDENTITY PRIMARY KEY,
    Code      varchar(20)   NOT NULL UNIQUE,
    Name      nvarchar(150) NOT NULL,
    Category  varchar(20)   NOT NULL
        CHECK (Category IN ('Consultation','Bed','Procedure','Lab','Pharmacy','Other')),
    Price     decimal(18,2) NOT NULL CHECK (Price >= 0),
    IsActive  bit           NOT NULL DEFAULT 1
);

/* ================= IPD ================= */
CREATE TABLE ipd.Ward (
    Id        int IDENTITY PRIMARY KEY,
    BranchId  int          NOT NULL REFERENCES core.Branch(Id),
    Name      nvarchar(100) NOT NULL,
    WardType  varchar(20)  NOT NULL CHECK (WardType IN ('General','Private','ICU','Maternity','Pediatric','Emergency')),
    IsActive  bit          NOT NULL DEFAULT 1,
    CONSTRAINT UQ_Ward UNIQUE (BranchId, Name)
);

CREATE TABLE ipd.Bed (
    Id        int IDENTITY PRIMARY KEY,
    WardId    int         NOT NULL REFERENCES ipd.Ward(Id),
    BranchId  int         NOT NULL REFERENCES core.Branch(Id),  -- denormalized for query filter
    BedNo     varchar(20) NOT NULL,
    ServiceId int         NOT NULL REFERENCES billing.Service(Id), -- daily bed charge
    Status    varchar(15) NOT NULL DEFAULT 'Available'
        CHECK (Status IN ('Available','Occupied','Cleaning','Maintenance')),
    RowVersion rowversion,
    CONSTRAINT UQ_Bed UNIQUE (WardId, BedNo)
);

CREATE TABLE ipd.Admission (
    Id                bigint IDENTITY PRIMARY KEY,
    BranchId          int          NOT NULL REFERENCES core.Branch(Id),
    PatientId         bigint       NOT NULL REFERENCES patient.Patient(Id),
    AdmittingDoctorId int          NOT NULL REFERENCES core.Doctor(Id),
    Status            varchar(12)  NOT NULL DEFAULT 'Requested'
        CHECK (Status IN ('Requested','Admitted','Discharged','Cancelled')),
    RequestedAt       datetime2    NOT NULL DEFAULT SYSUTCDATETIME(),
    AdmittedAt        datetime2    NULL,
    DischargedAt      datetime2    NULL,
    AdmissionReason   nvarchar(500) NULL,
    DischargeSummary  nvarchar(max) NULL,
    CreatedBy         uniqueidentifier NULL,
    RowVersion        rowversion,
    CONSTRAINT CK_Admission_Dates CHECK (DischargedAt IS NULL OR AdmittedAt IS NOT NULL)
);
CREATE INDEX IX_Admission_Patient ON ipd.Admission (PatientId, RequestedAt DESC);
CREATE INDEX IX_Admission_Active  ON ipd.Admission (BranchId, Status) WHERE Status IN ('Requested','Admitted');
-- A patient has at most one open admission at a time
CREATE UNIQUE INDEX UX_Admission_OpenPatient ON ipd.Admission (PatientId) WHERE Status IN ('Requested','Admitted');

CREATE TABLE ipd.BedAssignment (
    Id          bigint IDENTITY PRIMARY KEY,
    AdmissionId bigint    NOT NULL REFERENCES ipd.Admission(Id),
    BedId       int       NOT NULL REFERENCES ipd.Bed(Id),
    FromAt      datetime2 NOT NULL DEFAULT SYSUTCDATETIME(),
    ToAt        datetime2 NULL,            -- NULL = currently occupying
    CONSTRAINT CK_BedAssignment CHECK (ToAt IS NULL OR ToAt > FromAt)
);
-- One open assignment per bed, and one open assignment per admission
CREATE UNIQUE INDEX UX_BedAssignment_OpenBed       ON ipd.BedAssignment (BedId)       WHERE ToAt IS NULL;
CREATE UNIQUE INDEX UX_BedAssignment_OpenAdmission ON ipd.BedAssignment (AdmissionId) WHERE ToAt IS NULL;

/* ================= BILLING ================= */
CREATE TABLE billing.Invoice (
    Id            bigint IDENTITY PRIMARY KEY,
    InvoiceNo     varchar(30)   NOT NULL UNIQUE,   -- app: branchCode + '-' + NEXT VALUE FOR billing.InvoiceSeq
    BranchId      int           NOT NULL REFERENCES core.Branch(Id),
    PatientId     bigint        NOT NULL REFERENCES patient.Patient(Id),
    AppointmentId bigint        NULL REFERENCES opd.Appointment(Id),
    AdmissionId   bigint        NULL REFERENCES ipd.Admission(Id),
    Status        varchar(15)   NOT NULL DEFAULT 'Draft'
        CHECK (Status IN ('Draft','Finalized','PartiallyPaid','Paid','Void')),
    SubTotal      decimal(18,2) NOT NULL DEFAULT 0 CHECK (SubTotal >= 0),
    Discount      decimal(18,2) NOT NULL DEFAULT 0 CHECK (Discount >= 0),
    Total         AS (SubTotal - Discount) PERSISTED,
    PaidAmount    decimal(18,2) NOT NULL DEFAULT 0 CHECK (PaidAmount >= 0),
    VoidReason    nvarchar(300) NULL,
    CreatedAt     datetime2     NOT NULL DEFAULT SYSUTCDATETIME(),
    CreatedBy     uniqueidentifier NULL,
    FinalizedAt   datetime2     NULL,
    RowVersion    rowversion,
    CONSTRAINT CK_Invoice_Discount CHECK (Discount <= SubTotal)
);
CREATE INDEX IX_Invoice_Patient ON billing.Invoice (PatientId, CreatedAt DESC);
CREATE INDEX IX_Invoice_Branch  ON billing.Invoice (BranchId, CreatedAt DESC, Status);

CREATE TABLE billing.InvoiceLine (
    Id          bigint IDENTITY PRIMARY KEY,
    InvoiceId   bigint        NOT NULL REFERENCES billing.Invoice(Id),
    ServiceId   int           NOT NULL REFERENCES billing.Service(Id),
    Description nvarchar(200) NOT NULL,
    Quantity    decimal(9,2)  NOT NULL CHECK (Quantity > 0),
    UnitPrice   decimal(18,2) NOT NULL CHECK (UnitPrice >= 0),   -- price snapshot at billing time
    LineTotal   AS (CONVERT(decimal(18,2), Quantity * UnitPrice)) PERSISTED,
    SourceType  varchar(20)   NULL CHECK (SourceType IN ('Consultation','BedAssignment','Manual')),
    SourceId    bigint        NULL                                -- traceability to the origin row
);
CREATE INDEX IX_InvoiceLine_Invoice ON billing.InvoiceLine (InvoiceId);

CREATE TABLE billing.Payment (
    Id         bigint IDENTITY PRIMARY KEY,
    InvoiceId  bigint        NOT NULL REFERENCES billing.Invoice(Id),
    Kind       varchar(10)   NOT NULL CHECK (Kind IN ('Payment','Refund')),
    Method     varchar(10)   NOT NULL CHECK (Method IN ('Cash','Card','Transfer')),
    Amount     decimal(18,2) NOT NULL CHECK (Amount > 0),
    Reference  nvarchar(100) NULL,
    PaidAt     datetime2     NOT NULL DEFAULT SYSUTCDATETIME(),
    ReceivedBy uniqueidentifier NULL,
    Note       nvarchar(300) NULL
);
CREATE INDEX IX_Payment_Invoice ON billing.Payment (InvoiceId, PaidAt);
GO

/* ---------- Seed: first branch and sample services ---------- */
INSERT core.Branch (Code, Name) VALUES ('MAIN', N'Main Hospital');
INSERT billing.Service (Code, Name, Category, Price) VALUES
 ('CONS-GEN', N'General Consultation', 'Consultation', 50.00),
 ('BED-GEN',  N'General Ward Bed (per day)', 'Bed', 80.00),
 ('BED-PVT',  N'Private Room (per day)', 'Bed', 200.00),
 ('BED-ICU',  N'ICU Bed (per day)', 'Bed', 600.00);
GO
