using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Crm.Scheduling.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Allocation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "scheduling");

            migrationBuilder.CreateTable(
                name: "allocation_settings",
                schema: "scheduling",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false),
                    rotation_months = table.Column<int>(type: "integer", nullable: false),
                    offer_expiry_hours = table.Column<int>(type: "integer", nullable: false),
                    updated_by = table.Column<Guid>(type: "uuid", nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_allocation_settings", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "audits",
                schema: "scheduling",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    number = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    proforma_id = table.Column<Guid>(type: "uuid", nullable: false),
                    agreement_id = table.Column<Guid>(type: "uuid", nullable: false),
                    quotation_id = table.Column<Guid>(type: "uuid", nullable: false),
                    enrollment_id = table.Column<Guid>(type: "uuid", nullable: false),
                    company_id = table.Column<Guid>(type: "uuid", nullable: false),
                    paying_company_id = table.Column<Guid>(type: "uuid", nullable: false),
                    facility_id = table.Column<Guid>(type: "uuid", nullable: false),
                    scheme_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    man_days = table.Column<int>(type: "integer", nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    communication = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    window_from = table.Column<DateOnly>(type: "date", nullable: true),
                    window_to = table.Column<DateOnly>(type: "date", nullable: true),
                    client_confirmed = table.Column<bool>(type: "boolean", nullable: false),
                    has_date = table.Column<bool>(type: "boolean", nullable: false),
                    auditor_id = table.Column<Guid>(type: "uuid", nullable: true),
                    assigned_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_audits", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "number_counters",
                schema: "scheduling",
                columns: table => new
                {
                    series = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    year = table.Column<int>(type: "integer", nullable: false),
                    last_number = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_number_counters", x => new { x.series, x.year });
                });

            migrationBuilder.CreateTable(
                name: "audit_offers",
                schema: "scheduling",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    number = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    audit_id = table.Column<Guid>(type: "uuid", nullable: false),
                    auditor_id = table.Column<Guid>(type: "uuid", nullable: false),
                    fee = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    sent_on = table.Column<DateOnly>(type: "date", nullable: false),
                    expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    note = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    sent_by = table.Column<List<string>>(type: "text[]", nullable: false),
                    reply_channel = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    conflict_confirmed = table.Column<bool>(type: "boolean", nullable: false),
                    responded_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_by = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_audit_offers", x => x.id);
                    table.ForeignKey(
                        name: "fk_audit_offers_audits_audit_id",
                        column: x => x.audit_id,
                        principalSchema: "scheduling",
                        principalTable: "audits",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "audit_schedule_history_restricted",
                schema: "scheduling",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    audit_id = table.Column<Guid>(type: "uuid", nullable: false),
                    old_day = table.Column<DateOnly>(type: "date", nullable: true),
                    new_day = table.Column<DateOnly>(type: "date", nullable: false),
                    changed_by = table.Column<Guid>(type: "uuid", nullable: false),
                    changed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_audit_schedule_history_restricted", x => x.id);
                    table.ForeignKey(
                        name: "fk_audit_schedule_history_restricted_audits_audit_id",
                        column: x => x.audit_id,
                        principalSchema: "scheduling",
                        principalTable: "audits",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "audit_schedule_restricted",
                schema: "scheduling",
                columns: table => new
                {
                    audit_id = table.Column<Guid>(type: "uuid", nullable: false),
                    first_day = table.Column<DateOnly>(type: "date", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_audit_schedule_restricted", x => x.audit_id);
                    table.ForeignKey(
                        name: "fk_audit_schedule_restricted_audits_audit_id",
                        column: x => x.audit_id,
                        principalSchema: "scheduling",
                        principalTable: "audits",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_audit_offers_audit_id_created_at",
                schema: "scheduling",
                table: "audit_offers",
                columns: new[] { "audit_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_audit_offers_auditor_id",
                schema: "scheduling",
                table: "audit_offers",
                column: "auditor_id");

            migrationBuilder.CreateIndex(
                name: "ix_audit_offers_number",
                schema: "scheduling",
                table: "audit_offers",
                column: "number",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_audit_offers_one_open",
                schema: "scheduling",
                table: "audit_offers",
                column: "audit_id",
                unique: true,
                filter: "status = 'Offered'");

            migrationBuilder.CreateIndex(
                name: "ix_audit_schedule_history_restricted_audit_id",
                schema: "scheduling",
                table: "audit_schedule_history_restricted",
                column: "audit_id");

            migrationBuilder.CreateIndex(
                name: "ix_audits_auditor_id",
                schema: "scheduling",
                table: "audits",
                column: "auditor_id");

            migrationBuilder.CreateIndex(
                name: "ix_audits_number",
                schema: "scheduling",
                table: "audits",
                column: "number",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_audits_proforma_id",
                schema: "scheduling",
                table: "audits",
                column: "proforma_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_audits_status",
                schema: "scheduling",
                table: "audits",
                column: "status");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "allocation_settings",
                schema: "scheduling");

            migrationBuilder.DropTable(
                name: "audit_offers",
                schema: "scheduling");

            migrationBuilder.DropTable(
                name: "audit_schedule_history_restricted",
                schema: "scheduling");

            migrationBuilder.DropTable(
                name: "audit_schedule_restricted",
                schema: "scheduling");

            migrationBuilder.DropTable(
                name: "number_counters",
                schema: "scheduling");

            migrationBuilder.DropTable(
                name: "audits",
                schema: "scheduling");
        }
    }
}
