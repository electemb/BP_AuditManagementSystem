using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Crm.Scheduling.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PortalTracking : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateOnly>(
                name: "last_update_on",
                schema: "scheduling",
                table: "portal_records",
                type: "date",
                nullable: false,
                defaultValue: new DateOnly(1, 1, 1));

            migrationBuilder.AddColumn<DateOnly>(
                name: "published_on",
                schema: "scheduling",
                table: "portal_records",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "released_at",
                schema: "scheduling",
                table: "portal_records",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "released_through",
                schema: "scheduling",
                table: "portal_records",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "report_file_id",
                schema: "scheduling",
                table: "portal_records",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "report_file_name",
                schema: "scheduling",
                table: "portal_records",
                type: "character varying(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "report_link_expires_at",
                schema: "scheduling",
                table: "portal_records",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "report_link_hash",
                schema: "scheduling",
                table: "portal_records",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "stage",
                schema: "scheduling",
                table: "portal_records",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateOnly>(
                name: "submitted_on",
                schema: "scheduling",
                table: "portal_records",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "version",
                schema: "scheduling",
                table: "portal_records",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "portal_stage_history",
                schema: "scheduling",
                columns: table => new
                {
                    audit_id = table.Column<Guid>(type: "uuid", nullable: false),
                    stage = table.Column<int>(type: "integer", nullable: false),
                    name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    reached_on = table.Column<DateOnly>(type: "date", nullable: false),
                    recorded_by = table.Column<Guid>(type: "uuid", nullable: false),
                    recorded_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_portal_stage_history", x => new { x.audit_id, x.stage });
                    table.ForeignKey(
                        name: "fk_portal_stage_history_portal_records_audit_id",
                        column: x => x.audit_id,
                        principalSchema: "scheduling",
                        principalTable: "portal_records",
                        principalColumn: "audit_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_portal_records_report_link_hash",
                schema: "scheduling",
                table: "portal_records",
                column: "report_link_hash",
                unique: true);

            // References saved before stages were tracked. They are on the first stage since the day they were saved, in India.
            migrationBuilder.Sql("UPDATE scheduling.portal_records SET last_update_on = (updated_at AT TIME ZONE 'Asia/Kolkata')::date;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "portal_stage_history",
                schema: "scheduling");

            migrationBuilder.DropIndex(
                name: "ix_portal_records_report_link_hash",
                schema: "scheduling",
                table: "portal_records");

            migrationBuilder.DropColumn(
                name: "last_update_on",
                schema: "scheduling",
                table: "portal_records");

            migrationBuilder.DropColumn(
                name: "published_on",
                schema: "scheduling",
                table: "portal_records");

            migrationBuilder.DropColumn(
                name: "released_at",
                schema: "scheduling",
                table: "portal_records");

            migrationBuilder.DropColumn(
                name: "released_through",
                schema: "scheduling",
                table: "portal_records");

            migrationBuilder.DropColumn(
                name: "report_file_id",
                schema: "scheduling",
                table: "portal_records");

            migrationBuilder.DropColumn(
                name: "report_file_name",
                schema: "scheduling",
                table: "portal_records");

            migrationBuilder.DropColumn(
                name: "report_link_expires_at",
                schema: "scheduling",
                table: "portal_records");

            migrationBuilder.DropColumn(
                name: "report_link_hash",
                schema: "scheduling",
                table: "portal_records");

            migrationBuilder.DropColumn(
                name: "stage",
                schema: "scheduling",
                table: "portal_records");

            migrationBuilder.DropColumn(
                name: "submitted_on",
                schema: "scheduling",
                table: "portal_records");

            migrationBuilder.DropColumn(
                name: "version",
                schema: "scheduling",
                table: "portal_records");
        }
    }
}
