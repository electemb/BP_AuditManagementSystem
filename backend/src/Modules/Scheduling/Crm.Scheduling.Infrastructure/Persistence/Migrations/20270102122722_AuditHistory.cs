using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Crm.Scheduling.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AuditHistory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "audit_history",
                schema: "scheduling",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    audit_id = table.Column<Guid>(type: "uuid", nullable: false),
                    kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    detail = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    requested_by = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    charge = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: true),
                    at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_audit_history", x => x.id);
                    table.ForeignKey(
                        name: "fk_audit_history_audits_audit_id",
                        column: x => x.audit_id,
                        principalSchema: "scheduling",
                        principalTable: "audits",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_audit_history_audit_id",
                schema: "scheduling",
                table: "audit_history",
                column: "audit_id");

            // Audits opened before this table existed get the steps that are known from their own records.
            migrationBuilder.Sql("""
                INSERT INTO scheduling.audit_history (id, audit_id, kind, detail, at)
                SELECT gen_random_uuid(), id, 'ReadyToSchedule', 'Cleared by Finance', created_at FROM scheduling.audits
                UNION ALL
                SELECT gen_random_uuid(), id, 'Scheduled', NULL, assigned_at FROM scheduling.audits WHERE assigned_at IS NOT NULL
                UNION ALL
                SELECT gen_random_uuid(), audit_id, 'InProgress', CASE WHEN manual THEN 'Confirmed by Operations' ELSE 'Checked in' END, check_in_at
                FROM scheduling.visits
                UNION ALL
                SELECT gen_random_uuid(), audit_id, 'FieldworkDone', COALESCE(check_out_reason, 'Checked out'), check_out_at
                FROM scheduling.visits WHERE check_out_at IS NOT NULL;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "audit_history",
                schema: "scheduling");
        }
    }
}
