using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Crm.Infrastructure.Common.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AuditChain : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "hash",
                schema: "shared",
                table: "audit_entries",
                type: "character varying(64)",
                maxLength: 64,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<long>(
                name: "number",
                schema: "shared",
                table: "audit_entries",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.AddColumn<string>(
                name: "previous_hash",
                schema: "shared",
                table: "audit_entries",
                type: "character varying(64)",
                maxLength: 64,
                nullable: false,
                defaultValue: "");

            // The entries that are already there are numbered in the order they were written. Their
            // fingerprints are added when the application starts.
            migrationBuilder.Sql(
                """
                UPDATE shared.audit_entries AS e SET number = o.number
                FROM (SELECT id, row_number() OVER (ORDER BY occurred_at, id) AS number FROM shared.audit_entries) AS o
                WHERE o.id = e.id;
                """);

            migrationBuilder.CreateIndex(
                name: "ix_audit_entries_number",
                schema: "shared",
                table: "audit_entries",
                column: "number",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_audit_entries_number",
                schema: "shared",
                table: "audit_entries");

            migrationBuilder.DropColumn(
                name: "hash",
                schema: "shared",
                table: "audit_entries");

            migrationBuilder.DropColumn(
                name: "number",
                schema: "shared",
                table: "audit_entries");

            migrationBuilder.DropColumn(
                name: "previous_hash",
                schema: "shared",
                table: "audit_entries");
        }
    }
}
