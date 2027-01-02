using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Crm.Scheduling.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InternalReview : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "internal_reviews",
                schema: "scheduling",
                columns: table => new
                {
                    audit_id = table.Column<Guid>(type: "uuid", nullable: false),
                    reviewer_id = table.Column<Guid>(type: "uuid", nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    sent_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    sent_by = table.Column<Guid>(type: "uuid", nullable: false),
                    note = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    draft_file_id = table.Column<Guid>(type: "uuid", nullable: true),
                    draft_file_name = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                    times_returned = table.Column<int>(type: "integer", nullable: false),
                    comments = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    decided_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_internal_reviews", x => x.audit_id);
                    table.ForeignKey(
                        name: "fk_internal_reviews_audits_audit_id",
                        column: x => x.audit_id,
                        principalSchema: "scheduling",
                        principalTable: "audits",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "portal_records",
                schema: "scheduling",
                columns: table => new
                {
                    audit_id = table.Column<Guid>(type: "uuid", nullable: false),
                    reference = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    link = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    updated_by = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_portal_records", x => x.audit_id);
                    table.ForeignKey(
                        name: "fk_portal_records_audits_audit_id",
                        column: x => x.audit_id,
                        principalSchema: "scheduling",
                        principalTable: "audits",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_internal_reviews_status",
                schema: "scheduling",
                table: "internal_reviews",
                column: "status");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "internal_reviews",
                schema: "scheduling");

            migrationBuilder.DropTable(
                name: "portal_records",
                schema: "scheduling");
        }
    }
}
