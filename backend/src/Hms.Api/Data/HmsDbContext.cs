using System.Text.Json;
using Hms.Api.Billing;
using Hms.Api.Common;
using Hms.Api.Core;
using Hms.Api.Ipd;
using Hms.Api.Opd;
using Hms.Api.Patients;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Hms.Api.Data;

public class HmsDbContext(DbContextOptions<HmsDbContext> options, ICurrentUser currentUser)
    : IdentityDbContext<AppUser, AppRole, Guid>(options)
{
    public DbSet<Branch> Branches => Set<Branch>();
    public DbSet<Department> Departments => Set<Department>();
    public DbSet<UserBranch> UserBranches => Set<UserBranch>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<Staff> Staff => Set<Staff>();
    public DbSet<Doctor> Doctors => Set<Doctor>();
    public DbSet<DoctorSchedule> DoctorSchedules => Set<DoctorSchedule>();
    public DbSet<Appointment> Appointments => Set<Appointment>();
    public DbSet<Medicine> Medicines => Set<Medicine>();
    public DbSet<Consultation> Consultations => Set<Consultation>();
    public DbSet<Service> Services => Set<Service>();
    public DbSet<Ward> Wards => Set<Ward>();
    public DbSet<Bed> Beds => Set<Bed>();
    public DbSet<Admission> Admissions => Set<Admission>();
    public DbSet<BedAssignment> BedAssignments => Set<BedAssignment>();
    public DbSet<Patient> Patients => Set<Patient>();

    // Read by the query filters; EF re-evaluates it per context instance.
    private int[] VisibleBranchIds => currentUser.BranchIds;

    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b);
        b.HasDefaultSchema("core"); // Identity tables live in core; everything else names its schema.

        b.HasSequence<long>("MrnSeq", "patient").StartsAt(100001);

        b.Entity<Branch>(e =>
        {
            e.ToTable("Branch", "core");
            e.Property(x => x.Code).HasMaxLength(10).IsUnicode(false);
            e.HasIndex(x => x.Code).IsUnique();
            e.Property(x => x.Name).HasMaxLength(150);
            e.Property(x => x.Address).HasMaxLength(300);
            e.Property(x => x.Phone).HasMaxLength(30).IsUnicode(false);
            e.Property(x => x.CreatedAt).HasDefaultValueSql("SYSUTCDATETIME()");
        });

        b.Entity<Department>(e =>
        {
            e.ToTable("Department", "core");
            e.Property(x => x.Name).HasMaxLength(100);
            e.HasIndex(x => new { x.BranchId, x.Name }).IsUnique();
            e.HasOne<Branch>().WithMany().HasForeignKey(x => x.BranchId).OnDelete(DeleteBehavior.Restrict);
            e.HasQueryFilter(x => VisibleBranchIds.Contains(x.BranchId));
        });

        b.Entity<Staff>(e =>
        {
            e.ToTable("Staff", "core");
            e.Property(x => x.EmployeeNo).HasMaxLength(30).IsUnicode(false);
            e.HasIndex(x => x.EmployeeNo).IsUnique();
            e.Property(x => x.FullName).HasMaxLength(150);
            e.Property(x => x.StaffType).HasConversion<string>().HasMaxLength(20).IsUnicode(false);
            e.Property(x => x.Phone).HasMaxLength(30).IsUnicode(false);
            e.Property(x => x.Email).HasMaxLength(200);
            e.Property(x => x.CreatedAt).HasDefaultValueSql("SYSUTCDATETIME()");
            e.Property(x => x.RowVersion).IsRowVersion();
            e.HasIndex(x => x.UserId).IsUnique().HasFilter("[UserId] IS NOT NULL");
            e.HasOne<AppUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Branch>().WithMany().HasForeignKey(x => x.BranchId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Department>().WithMany().HasForeignKey(x => x.DepartmentId).OnDelete(DeleteBehavior.Restrict);
            e.HasQueryFilter(x => !x.IsDeleted && VisibleBranchIds.Contains(x.BranchId));
        });

        b.Entity<Doctor>(e =>
        {
            e.ToTable("Doctor", "core", t => t.HasCheckConstraint("CK_Doctor_Slot", "[DefaultSlotMinutes] BETWEEN 5 AND 120"));
            e.Property(x => x.Specialty).HasMaxLength(100);
            e.Property(x => x.LicenseNo).HasMaxLength(50).IsUnicode(false);
            e.HasIndex(x => x.LicenseNo).IsUnique();
            e.HasOne(x => x.Staff).WithOne(s => s.Doctor).HasForeignKey<Doctor>(x => x.StaffId).OnDelete(DeleteBehavior.Restrict);
            // A doctor is visible exactly when their staff record is.
            e.HasQueryFilter(x => !x.Staff.IsDeleted && VisibleBranchIds.Contains(x.Staff.BranchId));
        });

        b.Entity<DoctorSchedule>(e =>
        {
            e.ToTable("DoctorSchedule", "opd", t =>
            {
                t.HasCheckConstraint("CK_Schedule_Time", "[EndTime] > [StartTime]");
                t.HasCheckConstraint("CK_Schedule_Slot", "[SlotMinutes] BETWEEN 5 AND 120");
            });
            e.Property(x => x.DayOfWeek).HasConversion<byte>();
            e.Property(x => x.StartTime).HasColumnType("time(0)");
            e.Property(x => x.EndTime).HasColumnType("time(0)");
            e.HasOne<Doctor>().WithMany().HasForeignKey(x => x.DoctorId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Branch>().WithMany().HasForeignKey(x => x.BranchId).OnDelete(DeleteBehavior.Restrict);
            e.HasQueryFilter(x => VisibleBranchIds.Contains(x.BranchId));
        });

        b.Entity<Appointment>(e =>
        {
            e.ToTable("Appointment", "opd", t =>
            {
                t.HasCheckConstraint("CK_Appointment_Time", "[EndAt] > [StartAt]");
                t.HasCheckConstraint("CK_Appointment_Status",
                    "[Status] IN ('Booked','CheckedIn','InConsultation','Completed','Cancelled','NoShow')");
            });
            e.Property(x => x.StartAt).HasColumnType("datetime2(0)");
            e.Property(x => x.EndAt).HasColumnType("datetime2(0)");
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(15).IsUnicode(false);
            e.Property(x => x.Reason).HasMaxLength(300);
            e.Property(x => x.CancelReason).HasMaxLength(300);
            e.Property(x => x.CreatedAt).HasDefaultValueSql("SYSUTCDATETIME()");
            e.Property(x => x.RowVersion).IsRowVersion();
            e.HasOne<Branch>().WithMany().HasForeignKey(x => x.BranchId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Patient>().WithMany().HasForeignKey(x => x.PatientId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Doctor>().WithMany().HasForeignKey(x => x.DoctorId).OnDelete(DeleteBehavior.Restrict);
            // Core rule: a doctor cannot have two live appointments at the same start time.
            // Filtered indexes do not allow NOT IN, so the live statuses are listed.
            e.HasIndex(x => new { x.DoctorId, x.StartAt }).IsUnique()
                .HasFilter("[Status] IN ('Booked','CheckedIn','InConsultation','Completed')")
                .HasDatabaseName("UX_Appointment_DoctorSlot");
            e.HasIndex(x => new { x.BranchId, x.DoctorId, x.StartAt });
            e.HasIndex(x => new { x.PatientId, x.StartAt }).IsDescending(false, true);
            e.HasQueryFilter(x => VisibleBranchIds.Contains(x.BranchId));
        });

        b.Entity<Medicine>(e =>
        {
            e.ToTable("Medicine", "opd");
            e.Property(x => x.Name).HasMaxLength(150);
            e.Property(x => x.GenericName).HasMaxLength(150);
            e.Property(x => x.Form).HasMaxLength(30).IsUnicode(false);
            e.Property(x => x.Strength).HasMaxLength(30).IsUnicode(false);
            e.HasIndex(x => new { x.Name, x.Strength, x.Form }).IsUnique();
        });

        b.Entity<Consultation>(e =>
        {
            e.ToTable("Consultation", "opd", t => t.HasCheckConstraint("CK_Consultation_Spo2", "[Spo2Percent] IS NULL OR [Spo2Percent] BETWEEN 0 AND 100"));
            e.Property(x => x.ConsultedAt).HasDefaultValueSql("SYSUTCDATETIME()");
            e.Property(x => x.Complaint).HasMaxLength(1000);
            e.Property(x => x.TemperatureC).HasPrecision(4, 1);
            e.Property(x => x.WeightKg).HasPrecision(5, 2);
            e.Property(x => x.HeightCm).HasPrecision(5, 1);
            e.Property(x => x.Diagnosis).HasMaxLength(1000);
            e.Property(x => x.IcdCode).HasMaxLength(10).IsUnicode(false);
            e.Property(x => x.RowVersion).IsRowVersion();
            e.Ignore(x => x.IsCompleted);
            e.HasOne<Branch>().WithMany().HasForeignKey(x => x.BranchId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Patient>().WithMany().HasForeignKey(x => x.PatientId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Doctor>().WithMany().HasForeignKey(x => x.DoctorId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Appointment>().WithMany().HasForeignKey(x => x.AppointmentId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.AppointmentId).IsUnique().HasFilter("[AppointmentId] IS NOT NULL").HasDatabaseName("UX_Consultation_Appointment");
            e.HasIndex(x => new { x.PatientId, x.ConsultedAt }).IsDescending(false, true);
            e.HasQueryFilter(x => VisibleBranchIds.Contains(x.BranchId));

            // One prescription per consultation, reached only through it.
            e.OwnsOne(x => x.Prescription, rx =>
            {
                rx.ToTable("Prescription", "opd");
                rx.WithOwner().HasForeignKey("ConsultationId");
                rx.HasKey(x => x.Id);
                rx.HasIndex("ConsultationId").IsUnique();
                rx.Property(x => x.IssuedAt).HasDefaultValueSql("SYSUTCDATETIME()");
                rx.Property(x => x.Advice).HasMaxLength(1000);
                rx.OwnsMany(x => x.Items, item =>
                {
                    item.ToTable("PrescriptionItem", "opd", t => t.HasCheckConstraint("CK_PrescriptionItem_Days", "[DurationDays] > 0"));
                    item.WithOwner().HasForeignKey("PrescriptionId");
                    item.Property(x => x.Dosage).HasMaxLength(50);
                    item.Property(x => x.Frequency).HasMaxLength(50);
                    item.Property(x => x.Instructions).HasMaxLength(200);
                    item.HasOne<Medicine>().WithMany().HasForeignKey(x => x.MedicineId).OnDelete(DeleteBehavior.Restrict);
                });
            });
        });

        b.Entity<Service>(e =>
        {
            e.ToTable("Service", "billing", t => t.HasCheckConstraint("CK_Service_Price", "[Price] >= 0"));
            e.Property(x => x.Code).HasMaxLength(20).IsUnicode(false);
            e.HasIndex(x => x.Code).IsUnique();
            e.Property(x => x.Name).HasMaxLength(150);
            e.Property(x => x.Category).HasConversion<string>().HasMaxLength(20).IsUnicode(false);
            e.Property(x => x.Price).HasPrecision(18, 2);
        });

        b.Entity<Ward>(e =>
        {
            e.ToTable("Ward", "ipd");
            e.Property(x => x.Name).HasMaxLength(100);
            e.Property(x => x.WardType).HasConversion<string>().HasMaxLength(20).IsUnicode(false);
            e.HasIndex(x => new { x.BranchId, x.Name }).IsUnique();
            e.HasOne<Branch>().WithMany().HasForeignKey(x => x.BranchId).OnDelete(DeleteBehavior.Restrict);
            e.HasQueryFilter(x => VisibleBranchIds.Contains(x.BranchId));
        });

        b.Entity<Bed>(e =>
        {
            e.ToTable("Bed", "ipd");
            e.Property(x => x.BedNo).HasMaxLength(20).IsUnicode(false);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(15).IsUnicode(false);
            e.Property(x => x.RowVersion).IsRowVersion();
            e.HasIndex(x => new { x.WardId, x.BedNo }).IsUnique();
            e.HasOne<Ward>().WithMany().HasForeignKey(x => x.WardId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Branch>().WithMany().HasForeignKey(x => x.BranchId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Service>().WithMany().HasForeignKey(x => x.ServiceId).OnDelete(DeleteBehavior.Restrict);
            e.HasQueryFilter(x => VisibleBranchIds.Contains(x.BranchId));
        });

        b.Entity<Admission>(e =>
        {
            e.ToTable("Admission", "ipd", t => t.HasCheckConstraint("CK_Admission_Dates", "[DischargedAt] IS NULL OR [AdmittedAt] IS NOT NULL"));
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(12).IsUnicode(false);
            e.Property(x => x.RequestedAt).HasDefaultValueSql("SYSUTCDATETIME()");
            e.Property(x => x.AdmissionReason).HasMaxLength(500);
            e.Property(x => x.RowVersion).IsRowVersion();
            e.Ignore(x => x.CurrentAssignment);
            e.HasOne<Branch>().WithMany().HasForeignKey(x => x.BranchId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Patient>().WithMany().HasForeignKey(x => x.PatientId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Doctor>().WithMany().HasForeignKey(x => x.AdmittingDoctorId).OnDelete(DeleteBehavior.Restrict);
            e.HasMany(x => x.Assignments).WithOne(a => a.Admission).HasForeignKey(a => a.AdmissionId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.PatientId, x.RequestedAt }).IsDescending(false, true);
            e.HasIndex(x => new { x.BranchId, x.Status }).HasFilter("[Status] IN ('Requested','Admitted')").HasDatabaseName("IX_Admission_Active");
            // A patient is in at most one open admission (requested or admitted) at a time.
            e.HasIndex(x => x.PatientId).IsUnique().HasFilter("[Status] IN ('Requested','Admitted')").HasDatabaseName("UX_Admission_OpenPatient");
            e.HasQueryFilter(x => VisibleBranchIds.Contains(x.BranchId));
        });

        b.Entity<BedAssignment>(e =>
        {
            e.ToTable("BedAssignment", "ipd", t => t.HasCheckConstraint("CK_BedAssignment", "[ToAt] IS NULL OR [ToAt] > [FromAt]"));
            e.HasOne(x => x.Bed).WithMany().HasForeignKey(x => x.BedId).OnDelete(DeleteBehavior.Restrict);
            // One open assignment per bed, and one per admission: the database refuses double occupancy.
            e.HasIndex(x => x.BedId).IsUnique().HasFilter("[ToAt] IS NULL").HasDatabaseName("UX_BedAssignment_OpenBed");
            e.HasIndex(x => x.AdmissionId).IsUnique().HasFilter("[ToAt] IS NULL").HasDatabaseName("UX_BedAssignment_OpenAdmission");
            e.HasQueryFilter(x => VisibleBranchIds.Contains(x.Bed.BranchId));
        });

        b.Entity<UserBranch>(e =>
        {
            e.ToTable("UserBranch", "core");
            e.HasKey(x => new { x.UserId, x.BranchId });
            e.HasOne<AppUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne<Branch>().WithMany().HasForeignKey(x => x.BranchId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<AuditLog>(e =>
        {
            e.ToTable("AuditLog", "core");
            e.Property(x => x.OccurredAt).HasDefaultValueSql("SYSUTCDATETIME()");
            e.Property(x => x.Action).HasConversion<string>().HasMaxLength(20).IsUnicode(false);
            e.Property(x => x.EntityName).HasMaxLength(100).IsUnicode(false);
            e.Property(x => x.EntityId).HasMaxLength(50).IsUnicode(false);
            e.Property(x => x.IpAddress).HasMaxLength(45).IsUnicode(false);
            e.HasIndex(x => new { x.EntityName, x.EntityId, x.OccurredAt }).IsDescending(false, false, true);
            e.HasIndex(x => new { x.UserId, x.OccurredAt }).IsDescending(false, true);
        });

        b.Entity<RefreshToken>(e =>
        {
            e.ToTable("RefreshToken", "core");
            e.Property(x => x.TokenHash).HasMaxLength(64).IsUnicode(false);
            e.HasIndex(x => x.TokenHash).IsUnique();
            e.HasIndex(x => x.UserId);
            e.HasOne<AppUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<Patient>(e =>
        {
            e.ToTable("Patient", "patient");
            e.Property(x => x.Mrn).HasMaxLength(20).IsUnicode(false)
                .HasDefaultValueSql("'MRN' + CAST(NEXT VALUE FOR patient.MrnSeq AS varchar(18))");
            e.HasIndex(x => x.Mrn).IsUnique();
            e.Property(x => x.FirstName).HasMaxLength(100);
            e.Property(x => x.LastName).HasMaxLength(100);
            e.Property(x => x.Gender).HasConversion<string>().HasMaxLength(1).IsUnicode(false);
            e.Property(x => x.Phone).HasMaxLength(30).IsUnicode(false);
            e.Property(x => x.Email).HasMaxLength(200);
            e.Property(x => x.Address).HasMaxLength(300);
            e.Property(x => x.NationalId).HasMaxLength(30).IsUnicode(false);
            e.Property(x => x.BloodGroup).HasMaxLength(3).IsUnicode(false);
            e.Property(x => x.CreatedAt).HasDefaultValueSql("SYSUTCDATETIME()");
            e.Property(x => x.RowVersion).IsRowVersion();
            e.HasOne<Branch>().WithMany().HasForeignKey(x => x.RegisteredBranchId).OnDelete(DeleteBehavior.Restrict);

            e.HasIndex(x => new { x.LastName, x.FirstName }).HasFilter("[IsDeleted] = 0");
            e.HasIndex(x => x.Phone).HasFilter("[IsDeleted] = 0");
            e.HasIndex(x => x.NationalId).IsUnique().HasFilter("[NationalId] IS NOT NULL AND [IsDeleted] = 0");

            e.ToTable(t =>
            {
                t.HasCheckConstraint("CK_Patient_Gender", "[Gender] IN ('M','F','O')");
                t.HasCheckConstraint("CK_Patient_BloodGroup",
                    "[BloodGroup] IS NULL OR [BloodGroup] IN ('A+','A-','B+','B-','AB+','AB-','O+','O-')");
            });

            e.HasQueryFilter(x => !x.IsDeleted);

            // Children are only ever reached through their patient and replaced as a set.
            e.OwnsMany(x => x.EmergencyContacts, c =>
            {
                c.ToTable("EmergencyContact", "patient");
                c.WithOwner().HasForeignKey("PatientId");
                c.Property(x => x.Name).HasMaxLength(150);
                c.Property(x => x.Relationship).HasMaxLength(50);
                c.Property(x => x.Phone).HasMaxLength(30).IsUnicode(false);
            });
            e.OwnsMany(x => x.Allergies, a =>
            {
                a.ToTable("Allergy", "patient");
                a.WithOwner().HasForeignKey("PatientId");
                a.Property(x => x.Allergen).HasMaxLength(150);
                a.Property(x => x.Reaction).HasMaxLength(200);
                a.Property(x => x.Severity).HasConversion<string>().HasMaxLength(10).IsUnicode(false);
            });
        });
        MarkInstantsAsUtc(b);
    }

    private static readonly ValueConverter<DateTime, DateTime> UtcKind =
        new(v => v, v => DateTime.SpecifyKind(v, DateTimeKind.Utc));

    /// <summary>
    /// Instants are stored as UTC and must be read back as UTC so the JSON carries a "Z". Appointment times are
    /// hospital wall-clock times without an offset, so they are the one exception.
    /// </summary>
    private static void MarkInstantsAsUtc(ModelBuilder b)
    {
        foreach (var property in b.Model.GetEntityTypes().SelectMany(t => t.GetProperties())
                     .Where(p => p.ClrType == typeof(DateTime) || p.ClrType == typeof(DateTime?)))
        {
            var wallClock = property.DeclaringType.ClrType == typeof(Appointment) && property.Name is "StartAt" or "EndAt";
            if (!wallClock) property.SetValueConverter(UtcKind);
        }
    }

    /// <summary>Adds an audit row for the current user. The caller saves.</summary>
    public AuditLog Audit(AuditAction action, string entityName, object? entityId,
        string? oldValues = null, string? newValues = null)
    {
        var row = new AuditLog
        {
            OccurredAt = DateTime.UtcNow,
            UserId = currentUser.UserId,
            BranchId = currentUser.BranchId,
            Action = action,
            EntityName = entityName,
            EntityId = entityId?.ToString(),
            OldValues = oldValues,
            NewValues = newValues,
            IpAddress = currentUser.IpAddress,
        };
        AuditLogs.Add(row);
        return row;
    }

    /// <summary>
    /// Stamps created/updated fields, enforces branch ownership on writes, and records an audit row per change.
    /// Audit rows are saved in the same transaction so a change is never persisted without its trail.
    /// </summary>
    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken ct = default)
    {
        ChangeTracker.DetectChanges();
        var now = DateTime.UtcNow;
        var userId = currentUser.UserId;

        foreach (var entry in ChangeTracker.Entries())
        {
            if (entry.Entity is IBranchOwned owned && entry.State is EntityState.Added or EntityState.Modified
                && userId is not null && !currentUser.BranchIds.Contains(owned.BranchId))
                throw new UnauthorizedAccessException($"User has no access to branch {owned.BranchId}.");

            if (entry.Entity is not IStamped stamped) continue;
            if (entry.State == EntityState.Added) { stamped.CreatedAt = now; stamped.CreatedBy = userId; }
            else if (entry.State == EntityState.Modified) { stamped.UpdatedAt = now; stamped.UpdatedBy = userId; }
        }

        var pending = ChangeTracker.Entries<IAudited>()
            .Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
            .Select(e => (Entry: e, Action: ActionOf(e), Old: e.State == EntityState.Added ? null : Snapshot(e, original: true),
                New: e.State == EntityState.Deleted ? null : Snapshot(e, original: false)))
            .Where(p => p.Entry.State == EntityState.Added || p.Old is not null || p.New is not null)
            .ToList();

        if (pending.Count == 0) return await base.SaveChangesAsync(acceptAllChangesOnSuccess, ct);

        await using var tx = Database.CurrentTransaction is null ? await Database.BeginTransactionAsync(ct) : null;
        var saved = await base.SaveChangesAsync(acceptAllChangesOnSuccess, ct);
        foreach (var p in pending)
            Audit(p.Action, p.Entry.Metadata.ClrType.Name, p.Entry.Property("Id").CurrentValue, p.Old, p.New);
        await base.SaveChangesAsync(acceptAllChangesOnSuccess, ct);
        if (tx is not null) await tx.CommitAsync(ct);
        return saved;
    }

    private static AuditAction ActionOf(EntityEntry e) => e.State switch
    {
        EntityState.Added => AuditAction.Create,
        EntityState.Deleted => AuditAction.Delete,
        _ when e.Properties.Any(p => p.Metadata.Name == "IsDeleted" && p.IsModified && p.CurrentValue is true) => AuditAction.Delete,
        _ => AuditAction.Update,
    };

    /// <summary>Added/Deleted: all values. Modified: only the changed ones. Null when nothing changed.</summary>
    private static string? Snapshot(EntityEntry e, bool original)
    {
        var props = e.Properties.Where(p => p.Metadata.Name != "RowVersion" && !p.Metadata.IsPrimaryKey());
        if (e.State == EntityState.Modified) props = props.Where(p => p.IsModified);
        var values = props.ToDictionary(p => p.Metadata.Name, p => original ? p.OriginalValue : p.CurrentValue);
        return values.Count == 0 ? null : JsonSerializer.Serialize(values);
    }
}
