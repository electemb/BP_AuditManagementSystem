using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Crm.Scheduling.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class VisitsAndExpenses : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "check_in_radius_metres",
                schema: "scheduling",
                table: "allocation_settings",
                type: "integer",
                nullable: false,
                defaultValue: 500);

            migrationBuilder.CreateTable(
                name: "expenses",
                schema: "scheduling",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    number = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    audit_id = table.Column<Guid>(type: "uuid", nullable: false),
                    auditor_id = table.Column<Guid>(type: "uuid", nullable: false),
                    type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    from = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    to = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    kilometres = table.Column<decimal>(type: "numeric(8,1)", precision: 8, scale: 1, nullable: true),
                    spent_on = table.Column<DateOnly>(type: "date", nullable: false),
                    amount = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    description = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    receipt_file_id = table.Column<Guid>(type: "uuid", nullable: false),
                    receipt_file_name = table.Column<string>(type: "character varying(260)", maxLength: 260, nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    decided_by = table.Column<Guid>(type: "uuid", nullable: true),
                    decided_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_expenses", x => x.id);
                    table.ForeignKey(
                        name: "fk_expenses_audits_audit_id",
                        column: x => x.audit_id,
                        principalSchema: "scheduling",
                        principalTable: "audits",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "visits",
                schema: "scheduling",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    audit_id = table.Column<Guid>(type: "uuid", nullable: false),
                    auditor_id = table.Column<Guid>(type: "uuid", nullable: false),
                    check_in_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    check_in_latitude = table.Column<double>(type: "double precision", nullable: true),
                    check_in_longitude = table.Column<double>(type: "double precision", nullable: true),
                    distance_metres = table.Column<int>(type: "integer", nullable: true),
                    manual = table.Column<bool>(type: "boolean", nullable: false),
                    manual_reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    recorded_by = table.Column<Guid>(type: "uuid", nullable: false),
                    check_out_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    check_out_latitude = table.Column<double>(type: "double precision", nullable: true),
                    check_out_longitude = table.Column<double>(type: "double precision", nullable: true),
                    check_out_distance_metres = table.Column<int>(type: "integer", nullable: true),
                    check_out_by = table.Column<Guid>(type: "uuid", nullable: true),
                    check_out_reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_visits", x => x.id);
                    table.ForeignKey(
                        name: "fk_visits_audits_audit_id",
                        column: x => x.audit_id,
                        principalSchema: "scheduling",
                        principalTable: "audits",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_expenses_audit_id",
                schema: "scheduling",
                table: "expenses",
                column: "audit_id");

            migrationBuilder.CreateIndex(
                name: "ix_expenses_auditor_id",
                schema: "scheduling",
                table: "expenses",
                column: "auditor_id");

            migrationBuilder.CreateIndex(
                name: "ix_expenses_number",
                schema: "scheduling",
                table: "expenses",
                column: "number",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_expenses_status",
                schema: "scheduling",
                table: "expenses",
                column: "status");

            migrationBuilder.CreateIndex(
                name: "ix_visits_audit_id",
                schema: "scheduling",
                table: "visits",
                column: "audit_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_visits_auditor_id",
                schema: "scheduling",
                table: "visits",
                column: "auditor_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "expenses",
                schema: "scheduling");

            migrationBuilder.DropTable(
                name: "visits",
                schema: "scheduling");

            migrationBuilder.DropColumn(
                name: "check_in_radius_metres",
                schema: "scheduling",
                table: "allocation_settings");
        }
    }
}
