using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hms.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class Consultations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Consultation",
                schema: "opd",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    BranchId = table.Column<int>(type: "int", nullable: false),
                    PatientId = table.Column<long>(type: "bigint", nullable: false),
                    DoctorId = table.Column<int>(type: "int", nullable: false),
                    AppointmentId = table.Column<long>(type: "bigint", nullable: true),
                    ConsultedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    CompletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Complaint = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    BpSystolic = table.Column<short>(type: "smallint", nullable: true),
                    BpDiastolic = table.Column<short>(type: "smallint", nullable: true),
                    PulseBpm = table.Column<short>(type: "smallint", nullable: true),
                    TemperatureC = table.Column<decimal>(type: "decimal(4,1)", precision: 4, scale: 1, nullable: true),
                    Spo2Percent = table.Column<byte>(type: "tinyint", nullable: true),
                    WeightKg = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: true),
                    HeightCm = table.Column<decimal>(type: "decimal(5,1)", precision: 5, scale: 1, nullable: true),
                    Diagnosis = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    IcdCode = table.Column<string>(type: "varchar(10)", unicode: false, maxLength: 10, nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Consultation", x => x.Id);
                    table.CheckConstraint("CK_Consultation_Spo2", "[Spo2Percent] IS NULL OR [Spo2Percent] BETWEEN 0 AND 100");
                    table.ForeignKey(
                        name: "FK_Consultation_Appointment_AppointmentId",
                        column: x => x.AppointmentId,
                        principalSchema: "opd",
                        principalTable: "Appointment",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Consultation_Branch_BranchId",
                        column: x => x.BranchId,
                        principalSchema: "core",
                        principalTable: "Branch",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Consultation_Doctor_DoctorId",
                        column: x => x.DoctorId,
                        principalSchema: "core",
                        principalTable: "Doctor",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Consultation_Patient_PatientId",
                        column: x => x.PatientId,
                        principalSchema: "patient",
                        principalTable: "Patient",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Medicine",
                schema: "opd",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Name = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    GenericName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    Form = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: true),
                    Strength = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Medicine", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Prescription",
                schema: "opd",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    IssuedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    Advice = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    ConsultationId = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Prescription", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Prescription_Consultation_ConsultationId",
                        column: x => x.ConsultationId,
                        principalSchema: "opd",
                        principalTable: "Consultation",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "PrescriptionItem",
                schema: "opd",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PrescriptionId = table.Column<long>(type: "bigint", nullable: false),
                    MedicineId = table.Column<int>(type: "int", nullable: false),
                    Dosage = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Frequency = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    DurationDays = table.Column<short>(type: "smallint", nullable: false),
                    Instructions = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PrescriptionItem", x => new { x.PrescriptionId, x.Id });
                    table.CheckConstraint("CK_PrescriptionItem_Days", "[DurationDays] > 0");
                    table.ForeignKey(
                        name: "FK_PrescriptionItem_Medicine_MedicineId",
                        column: x => x.MedicineId,
                        principalSchema: "opd",
                        principalTable: "Medicine",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PrescriptionItem_Prescription_PrescriptionId",
                        column: x => x.PrescriptionId,
                        principalSchema: "opd",
                        principalTable: "Prescription",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Consultation_BranchId",
                schema: "opd",
                table: "Consultation",
                column: "BranchId");

            migrationBuilder.CreateIndex(
                name: "IX_Consultation_DoctorId",
                schema: "opd",
                table: "Consultation",
                column: "DoctorId");

            migrationBuilder.CreateIndex(
                name: "IX_Consultation_PatientId_ConsultedAt",
                schema: "opd",
                table: "Consultation",
                columns: new[] { "PatientId", "ConsultedAt" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "UX_Consultation_Appointment",
                schema: "opd",
                table: "Consultation",
                column: "AppointmentId",
                unique: true,
                filter: "[AppointmentId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Medicine_Name_Strength_Form",
                schema: "opd",
                table: "Medicine",
                columns: new[] { "Name", "Strength", "Form" },
                unique: true,
                filter: "[Strength] IS NOT NULL AND [Form] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Prescription_ConsultationId",
                schema: "opd",
                table: "Prescription",
                column: "ConsultationId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PrescriptionItem_MedicineId",
                schema: "opd",
                table: "PrescriptionItem",
                column: "MedicineId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PrescriptionItem",
                schema: "opd");

            migrationBuilder.DropTable(
                name: "Medicine",
                schema: "opd");

            migrationBuilder.DropTable(
                name: "Prescription",
                schema: "opd");

            migrationBuilder.DropTable(
                name: "Consultation",
                schema: "opd");
        }
    }
}
