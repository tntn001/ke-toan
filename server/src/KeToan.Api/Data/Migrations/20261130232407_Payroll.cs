using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KeToan.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class Payroll : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "employees",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    FullName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    IdNumber = table.Column<string>(type: "text", nullable: true),
                    SocialInsuranceNo = table.Column<string>(type: "text", nullable: true),
                    BirthDate = table.Column<DateOnly>(type: "date", nullable: true),
                    Email = table.Column<string>(type: "text", nullable: true),
                    Phone = table.Column<string>(type: "text", nullable: true),
                    BankAccount = table.Column<string>(type: "text", nullable: true),
                    BankName = table.Column<string>(type: "text", nullable: true),
                    Position = table.Column<string>(type: "text", nullable: true),
                    ContractType = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    ContractNo = table.Column<string>(type: "text", nullable: true),
                    StartDate = table.Column<DateOnly>(type: "date", nullable: false),
                    EndDate = table.Column<DateOnly>(type: "date", nullable: true),
                    BaseSalary = table.Column<decimal>(type: "numeric(19,4)", nullable: false),
                    InsuranceSalary = table.Column<decimal>(type: "numeric(19,4)", nullable: true),
                    TaxableAllowance = table.Column<decimal>(type: "numeric(19,4)", nullable: false),
                    NonTaxableAllowance = table.Column<decimal>(type: "numeric(19,4)", nullable: false),
                    Dependents = table.Column<int>(type: "integer", nullable: false),
                    SocialInsurance = table.Column<bool>(type: "boolean", nullable: false),
                    Unemployment = table.Column<bool>(type: "boolean", nullable: true),
                    PitMethod = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    ExpenseAccount = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    PayableAccount = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    ProjectId = table.Column<Guid>(type: "uuid", nullable: true),
                    PartnerId = table.Column<Guid>(type: "uuid", nullable: true),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    Note = table.Column<string>(type: "text", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_employees", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "legal_parameters",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Key = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    EffectiveFrom = table.Column<DateOnly>(type: "date", nullable: false),
                    Value = table.Column<decimal>(type: "numeric(19,4)", nullable: false),
                    Source = table.Column<string>(type: "text", nullable: false),
                    Verified = table.Column<bool>(type: "boolean", nullable: false),
                    Note = table.Column<string>(type: "text", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_legal_parameters", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "payroll_runs",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Year = table.Column<int>(type: "integer", nullable: false),
                    Month = table.Column<int>(type: "integer", nullable: false),
                    StandardDays = table.Column<decimal>(type: "numeric(19,4)", nullable: false),
                    Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    VoucherId = table.Column<Guid>(type: "uuid", nullable: true),
                    ParamsJson = table.Column<string>(type: "jsonb", nullable: true),
                    Note = table.Column<string>(type: "text", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_payroll_runs", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "pit_brackets",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    EffectiveFrom = table.Column<DateOnly>(type: "date", nullable: false),
                    Level = table.Column<int>(type: "integer", nullable: false),
                    UpTo = table.Column<decimal>(type: "numeric(19,4)", nullable: true),
                    Rate = table.Column<decimal>(type: "numeric(19,4)", nullable: false),
                    Source = table.Column<string>(type: "text", nullable: false),
                    Verified = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_pit_brackets", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "payroll_lines",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PayrollRunId = table.Column<Guid>(type: "uuid", nullable: false),
                    EmployeeId = table.Column<Guid>(type: "uuid", nullable: false),
                    EmployeeCode = table.Column<string>(type: "text", nullable: false),
                    EmployeeName = table.Column<string>(type: "text", nullable: false),
                    ContractType = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    PitMethod = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    ExpenseAccount = table.Column<string>(type: "text", nullable: false),
                    PayableAccount = table.Column<string>(type: "text", nullable: false),
                    PartnerId = table.Column<Guid>(type: "uuid", nullable: true),
                    ProjectId = table.Column<Guid>(type: "uuid", nullable: true),
                    BaseSalary = table.Column<decimal>(type: "numeric(19,4)", nullable: false),
                    WorkDays = table.Column<decimal>(type: "numeric(19,4)", nullable: false),
                    TaxableAllowance = table.Column<decimal>(type: "numeric(19,4)", nullable: false),
                    NonTaxableAllowance = table.Column<decimal>(type: "numeric(19,4)", nullable: false),
                    Bonus = table.Column<decimal>(type: "numeric(19,4)", nullable: false),
                    OtherDeduction = table.Column<decimal>(type: "numeric(19,4)", nullable: false),
                    Dependents = table.Column<int>(type: "integer", nullable: false),
                    SocialInsurance = table.Column<bool>(type: "boolean", nullable: false),
                    Unemployment = table.Column<bool>(type: "boolean", nullable: false),
                    InsuranceSalary = table.Column<decimal>(type: "numeric(19,4)", nullable: false),
                    Salary = table.Column<decimal>(type: "numeric(19,4)", nullable: false),
                    Gross = table.Column<decimal>(type: "numeric(19,4)", nullable: false),
                    InsuranceBase = table.Column<decimal>(type: "numeric(19,4)", nullable: false),
                    UnemploymentBase = table.Column<decimal>(type: "numeric(19,4)", nullable: false),
                    EeSocial = table.Column<decimal>(type: "numeric(19,4)", nullable: false),
                    EeHealth = table.Column<decimal>(type: "numeric(19,4)", nullable: false),
                    EeUnemployment = table.Column<decimal>(type: "numeric(19,4)", nullable: false),
                    ErSocial = table.Column<decimal>(type: "numeric(19,4)", nullable: false),
                    ErHealth = table.Column<decimal>(type: "numeric(19,4)", nullable: false),
                    ErUnemployment = table.Column<decimal>(type: "numeric(19,4)", nullable: false),
                    ErUnionFee = table.Column<decimal>(type: "numeric(19,4)", nullable: false),
                    TaxableIncome = table.Column<decimal>(type: "numeric(19,4)", nullable: false),
                    FamilyDeduction = table.Column<decimal>(type: "numeric(19,4)", nullable: false),
                    AssessableIncome = table.Column<decimal>(type: "numeric(19,4)", nullable: false),
                    Pit = table.Column<decimal>(type: "numeric(19,4)", nullable: false),
                    NetPay = table.Column<decimal>(type: "numeric(19,4)", nullable: false),
                    Warnings = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_payroll_lines", x => x.Id);
                    table.ForeignKey(
                        name: "FK_payroll_lines_payroll_runs_PayrollRunId",
                        column: x => x.PayrollRunId,
                        principalTable: "payroll_runs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_employees_Code",
                table: "employees",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_legal_parameters_Key_EffectiveFrom",
                table: "legal_parameters",
                columns: new[] { "Key", "EffectiveFrom" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_payroll_lines_PayrollRunId",
                table: "payroll_lines",
                column: "PayrollRunId");

            migrationBuilder.CreateIndex(
                name: "IX_payroll_runs_Year_Month",
                table: "payroll_runs",
                columns: new[] { "Year", "Month" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_pit_brackets_EffectiveFrom_Level",
                table: "pit_brackets",
                columns: new[] { "EffectiveFrom", "Level" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "employees");

            migrationBuilder.DropTable(
                name: "legal_parameters");

            migrationBuilder.DropTable(
                name: "payroll_lines");

            migrationBuilder.DropTable(
                name: "pit_brackets");

            migrationBuilder.DropTable(
                name: "payroll_runs");
        }
    }
}
