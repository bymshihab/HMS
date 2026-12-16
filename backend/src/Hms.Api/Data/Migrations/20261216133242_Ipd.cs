using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hms.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class Ipd : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "ipd");

            migrationBuilder.EnsureSchema(
                name: "billing");

            migrationBuilder.CreateTable(
                name: "Admission",
                schema: "ipd",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    BranchId = table.Column<int>(type: "int", nullable: false),
                    PatientId = table.Column<long>(type: "bigint", nullable: false),
                    AdmittingDoctorId = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<string>(type: "varchar(12)", unicode: false, maxLength: 12, nullable: false),
                    RequestedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    AdmittedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DischargedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    AdmissionReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    DischargeSummary = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Admission", x => x.Id);
                    table.CheckConstraint("CK_Admission_Dates", "[DischargedAt] IS NULL OR [AdmittedAt] IS NOT NULL");
                    table.ForeignKey(
                        name: "FK_Admission_Branch_BranchId",
                        column: x => x.BranchId,
                        principalSchema: "core",
                        principalTable: "Branch",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Admission_Doctor_AdmittingDoctorId",
                        column: x => x.AdmittingDoctorId,
                        principalSchema: "core",
                        principalTable: "Doctor",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Admission_Patient_PatientId",
                        column: x => x.PatientId,
                        principalSchema: "patient",
                        principalTable: "Patient",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Service",
                schema: "billing",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Code = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    Category = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false),
                    Price = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Service", x => x.Id);
                    table.CheckConstraint("CK_Service_Price", "[Price] >= 0");
                });

            migrationBuilder.CreateTable(
                name: "Ward",
                schema: "ipd",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    BranchId = table.Column<int>(type: "int", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    WardType = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Ward", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Ward_Branch_BranchId",
                        column: x => x.BranchId,
                        principalSchema: "core",
                        principalTable: "Branch",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Bed",
                schema: "ipd",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    WardId = table.Column<int>(type: "int", nullable: false),
                    BranchId = table.Column<int>(type: "int", nullable: false),
                    BedNo = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false),
                    ServiceId = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<string>(type: "varchar(15)", unicode: false, maxLength: 15, nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Bed", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Bed_Branch_BranchId",
                        column: x => x.BranchId,
                        principalSchema: "core",
                        principalTable: "Branch",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Bed_Service_ServiceId",
                        column: x => x.ServiceId,
                        principalSchema: "billing",
                        principalTable: "Service",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Bed_Ward_WardId",
                        column: x => x.WardId,
                        principalSchema: "ipd",
                        principalTable: "Ward",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "BedAssignment",
                schema: "ipd",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    AdmissionId = table.Column<long>(type: "bigint", nullable: false),
                    BedId = table.Column<int>(type: "int", nullable: false),
                    FromAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ToAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BedAssignment", x => x.Id);
                    table.CheckConstraint("CK_BedAssignment", "[ToAt] IS NULL OR [ToAt] > [FromAt]");
                    table.ForeignKey(
                        name: "FK_BedAssignment_Admission_AdmissionId",
                        column: x => x.AdmissionId,
                        principalSchema: "ipd",
                        principalTable: "Admission",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BedAssignment_Bed_BedId",
                        column: x => x.BedId,
                        principalSchema: "ipd",
                        principalTable: "Bed",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Admission_Active",
                schema: "ipd",
                table: "Admission",
                columns: new[] { "BranchId", "Status" },
                filter: "[Status] IN ('Requested','Admitted')");

            migrationBuilder.CreateIndex(
                name: "IX_Admission_AdmittingDoctorId",
                schema: "ipd",
                table: "Admission",
                column: "AdmittingDoctorId");

            migrationBuilder.CreateIndex(
                name: "IX_Admission_PatientId_RequestedAt",
                schema: "ipd",
                table: "Admission",
                columns: new[] { "PatientId", "RequestedAt" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "UX_Admission_OpenPatient",
                schema: "ipd",
                table: "Admission",
                column: "PatientId",
                unique: true,
                filter: "[Status] IN ('Requested','Admitted')");

            migrationBuilder.CreateIndex(
                name: "IX_Bed_BranchId",
                schema: "ipd",
                table: "Bed",
                column: "BranchId");

            migrationBuilder.CreateIndex(
                name: "IX_Bed_ServiceId",
                schema: "ipd",
                table: "Bed",
                column: "ServiceId");

            migrationBuilder.CreateIndex(
                name: "IX_Bed_WardId_BedNo",
                schema: "ipd",
                table: "Bed",
                columns: new[] { "WardId", "BedNo" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_BedAssignment_OpenAdmission",
                schema: "ipd",
                table: "BedAssignment",
                column: "AdmissionId",
                unique: true,
                filter: "[ToAt] IS NULL");

            migrationBuilder.CreateIndex(
                name: "UX_BedAssignment_OpenBed",
                schema: "ipd",
                table: "BedAssignment",
                column: "BedId",
                unique: true,
                filter: "[ToAt] IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Service_Code",
                schema: "billing",
                table: "Service",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Ward_BranchId_Name",
                schema: "ipd",
                table: "Ward",
                columns: new[] { "BranchId", "Name" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "BedAssignment",
                schema: "ipd");

            migrationBuilder.DropTable(
                name: "Admission",
                schema: "ipd");

            migrationBuilder.DropTable(
                name: "Bed",
                schema: "ipd");

            migrationBuilder.DropTable(
                name: "Service",
                schema: "billing");

            migrationBuilder.DropTable(
                name: "Ward",
                schema: "ipd");
        }
    }
}
