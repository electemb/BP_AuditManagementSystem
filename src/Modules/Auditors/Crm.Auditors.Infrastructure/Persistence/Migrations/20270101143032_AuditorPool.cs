using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Crm.Auditors.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AuditorPool : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "auditors");

            migrationBuilder.CreateTable(
                name: "audit_firms",
                schema: "auditors",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    city = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    tax_id = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    contact_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    phone = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    email = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    contract_from = table.Column<DateOnly>(type: "date", nullable: false),
                    contract_to = table.Column<DateOnly>(type: "date", nullable: false),
                    contract_file_id = table.Column<Guid>(type: "uuid", nullable: true),
                    contract_file_name = table.Column<string>(type: "character varying(260)", maxLength: 260, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_audit_firms", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "auditors",
                schema: "auditors",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    full_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    firm_id = table.Column<Guid>(type: "uuid", nullable: true),
                    base_city = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    latitude = table.Column<double>(type: "double precision", nullable: false),
                    longitude = table.Column<double>(type: "double precision", nullable: false),
                    phone = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    email = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    languages = table.Column<List<string>>(type: "text[]", nullable: false),
                    regions = table.Column<List<string>>(type: "text[]", nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    fee_basis = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    rate = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    rate_valid_from = table.Column<DateOnly>(type: "date", nullable: true),
                    rate_valid_to = table.Column<DateOnly>(type: "date", nullable: true),
                    protected_pan = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    pan_tail = table.Column<string>(type: "character varying(4)", maxLength: 4, nullable: true),
                    id_file_id = table.Column<Guid>(type: "uuid", nullable: true),
                    id_file_name = table.Column<string>(type: "character varying(260)", maxLength: 260, nullable: true),
                    kyc_verified = table.Column<bool>(type: "boolean", nullable: false),
                    terms_signed = table.Column<bool>(type: "boolean", nullable: false),
                    nda_signed = table.Column<bool>(type: "boolean", nullable: false),
                    bank_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    ifsc = table.Column<string>(type: "character varying(11)", maxLength: 11, nullable: true),
                    protected_account_number = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    account_tail = table.Column<string>(type: "character varying(4)", maxLength: 4, nullable: true),
                    account_length = table.Column<int>(type: "integer", nullable: false),
                    joined_on = table.Column<DateOnly>(type: "date", nullable: false),
                    ended_on = table.Column<DateOnly>(type: "date", nullable: true),
                    end_reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_by = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_auditors", x => x.id);
                    table.ForeignKey(
                        name: "fk_auditors_audit_firms_firm_id",
                        column: x => x.firm_id,
                        principalSchema: "auditors",
                        principalTable: "audit_firms",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "availability_periods",
                schema: "auditors",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    auditor_id = table.Column<Guid>(type: "uuid", nullable: false),
                    kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    label = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    from = table.Column<DateOnly>(type: "date", nullable: false),
                    to = table.Column<DateOnly>(type: "date", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_availability_periods", x => x.id);
                    table.ForeignKey(
                        name: "fk_availability_periods_auditors_auditor_id",
                        column: x => x.auditor_id,
                        principalSchema: "auditors",
                        principalTable: "auditors",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "conflict_declarations",
                schema: "auditors",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    auditor_id = table.Column<Guid>(type: "uuid", nullable: false),
                    company_id = table.Column<Guid>(type: "uuid", nullable: false),
                    reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    declared_on = table.Column<DateOnly>(type: "date", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_conflict_declarations", x => x.id);
                    table.ForeignKey(
                        name: "fk_conflict_declarations_auditors_auditor_id",
                        column: x => x.auditor_id,
                        principalSchema: "auditors",
                        principalTable: "auditors",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "qualifications",
                schema: "auditors",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    auditor_id = table.Column<Guid>(type: "uuid", nullable: false),
                    scheme_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    registration_number = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    valid_from = table.Column<DateOnly>(type: "date", nullable: false),
                    valid_to = table.Column<DateOnly>(type: "date", nullable: false),
                    proof_file_id = table.Column<Guid>(type: "uuid", nullable: true),
                    proof_file_name = table.Column<string>(type: "character varying(260)", maxLength: 260, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_qualifications", x => x.id);
                    table.ForeignKey(
                        name: "fk_qualifications_auditors_auditor_id",
                        column: x => x.auditor_id,
                        principalSchema: "auditors",
                        principalTable: "auditors",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_audit_firms_name",
                schema: "auditors",
                table: "audit_firms",
                column: "name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_auditors_email",
                schema: "auditors",
                table: "auditors",
                column: "email",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_auditors_firm_id",
                schema: "auditors",
                table: "auditors",
                column: "firm_id");

            migrationBuilder.CreateIndex(
                name: "ix_auditors_user_id",
                schema: "auditors",
                table: "auditors",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "ix_availability_periods_auditor_id",
                schema: "auditors",
                table: "availability_periods",
                column: "auditor_id");

            migrationBuilder.CreateIndex(
                name: "ix_conflict_declarations_auditor_id",
                schema: "auditors",
                table: "conflict_declarations",
                column: "auditor_id");

            migrationBuilder.CreateIndex(
                name: "ix_conflict_declarations_company_id",
                schema: "auditors",
                table: "conflict_declarations",
                column: "company_id");

            migrationBuilder.CreateIndex(
                name: "ix_qualifications_auditor_id",
                schema: "auditors",
                table: "qualifications",
                column: "auditor_id");

            migrationBuilder.CreateIndex(
                name: "ix_qualifications_scheme_code_valid_to",
                schema: "auditors",
                table: "qualifications",
                columns: new[] { "scheme_code", "valid_to" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "availability_periods",
                schema: "auditors");

            migrationBuilder.DropTable(
                name: "conflict_declarations",
                schema: "auditors");

            migrationBuilder.DropTable(
                name: "qualifications",
                schema: "auditors");

            migrationBuilder.DropTable(
                name: "auditors",
                schema: "auditors");

            migrationBuilder.DropTable(
                name: "audit_firms",
                schema: "auditors");
        }
    }
}
