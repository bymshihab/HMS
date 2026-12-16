# HMS ER Diagram (MVP, multi-branch)

Render in GitHub, VS Code (Mermaid preview) or https://mermaid.live.

```mermaid
erDiagram
    BRANCH ||--o{ DEPARTMENT : has
    BRANCH ||--o{ STAFF : employs
    BRANCH ||--o{ USER_BRANCH : grants
    DEPARTMENT ||--o{ STAFF : groups
    STAFF ||--o| DOCTOR : "is a"

    BRANCH ||--o{ PATIENT : "registered at"
    PATIENT ||--o{ EMERGENCY_CONTACT : has
    PATIENT ||--o{ ALLERGY : has

    DOCTOR ||--o{ DOCTOR_SCHEDULE : works
    BRANCH ||--o{ DOCTOR_SCHEDULE : at
    PATIENT ||--o{ APPOINTMENT : books
    DOCTOR ||--o{ APPOINTMENT : attends
    BRANCH ||--o{ APPOINTMENT : at
    APPOINTMENT ||--o| CONSULTATION : results_in
    PATIENT ||--o{ CONSULTATION : has
    DOCTOR ||--o{ CONSULTATION : performs
    CONSULTATION ||--o{ PRESCRIPTION : issues
    PRESCRIPTION ||--o{ PRESCRIPTION_ITEM : contains
    MEDICINE ||--o{ PRESCRIPTION_ITEM : "prescribed as"

    BRANCH ||--o{ WARD : has
    WARD ||--o{ BED : contains
    SERVICE ||--o{ BED : "daily charge"
    PATIENT ||--o{ ADMISSION : admitted
    DOCTOR ||--o{ ADMISSION : requests
    ADMISSION ||--o{ BED_ASSIGNMENT : "occupies over time"
    BED ||--o{ BED_ASSIGNMENT : "assigned in"

    PATIENT ||--o{ INVOICE : billed
    BRANCH ||--o{ INVOICE : issues
    APPOINTMENT ||--o| INVOICE : "may bill"
    ADMISSION ||--o| INVOICE : "may bill"
    INVOICE ||--o{ INVOICE_LINE : contains
    SERVICE ||--o{ INVOICE_LINE : "priced by"
    INVOICE ||--o{ PAYMENT : "paid by"

    BRANCH { int Id PK
             string Code UK
             string Name }
    STAFF { int Id PK
            guid UserId UK
            int BranchId FK
            string StaffType }
    DOCTOR { int Id PK
             int StaffId FK
             string Specialty
             string LicenseNo UK }
    PATIENT { bigint Id PK
              string Mrn UK
              string FirstName
              string LastName
              date DateOfBirth
              int RegisteredBranchId FK }
    APPOINTMENT { bigint Id PK
                  int BranchId FK
                  bigint PatientId FK
                  int DoctorId FK
                  datetime2 StartAt
                  string Status }
    CONSULTATION { bigint Id PK
                   bigint AppointmentId FK
                   string Diagnosis }
    ADMISSION { bigint Id PK
                bigint PatientId FK
                string Status
                datetime2 AdmittedAt
                datetime2 DischargedAt }
    BED { int Id PK
          int WardId FK
          string BedNo
          string Status }
    BED_ASSIGNMENT { bigint Id PK
                     bigint AdmissionId FK
                     int BedId FK
                     datetime2 FromAt
                     datetime2 ToAt }
    INVOICE { bigint Id PK
              string InvoiceNo UK
              string Status
              decimal SubTotal
              decimal Discount
              decimal PaidAmount }
    INVOICE_LINE { bigint Id PK
                   bigint InvoiceId FK
                   int ServiceId FK
                   decimal UnitPrice }
    PAYMENT { bigint Id PK
              bigint InvoiceId FK
              string Kind
              decimal Amount }
```

## Branch scoping

| Scope | Tables |
|---|---|
| **Hospital-wide** (no BranchId filter) | Patient, EmergencyContact, Allergy, Medicine, Service |
| **Branch-owned** (global query filter on `BranchId`) | Department, Staff, DoctorSchedule, Appointment, Consultation, Ward, Bed, Admission, Invoice |
| **Inherits via parent** (filtered through the parent) | PrescriptionItem, BedAssignment, InvoiceLine, Payment |

EF Core filter sketch:
```csharp
modelBuilder.Entity<Appointment>()
    .HasQueryFilter(a => _currentUser.BranchIds.Contains(a.BranchId));
```

## Rules enforced in the database
| Rule | Mechanism |
|---|---|
| No double-booked doctor | Unique filtered index `UX_Appointment_DoctorSlot` |
| One open bed per admission, one admission per bed | Unique filtered indexes on `BedAssignment` where `ToAt IS NULL` |
| No negative money, discount <= subtotal | CHECK constraints |
| Invoice total and line total consistent | Persisted computed columns |
| Optimistic concurrency | `rowversion` on mutable tables |
| No duplicate national ID | Unique filtered index on non-deleted patients |

## Rules enforced in code (not expressible in SQL)
- Admission state transitions (`Requested -> Admitted -> Discharged`)
- Bed status follows assignment (Occupied on assign, Cleaning on discharge)
- Appointment must fall inside a `DoctorSchedule` window
- A finalized invoice is immutable
- Invoice lines are generated from consultations and bed-days (`SourceType` + `SourceId`)
