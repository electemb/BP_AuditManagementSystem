using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Crm.Scheduling.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PortalRecordStages : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<List<string>>(
                name: "stages",
                schema: "scheduling",
                table: "portal_records",
                type: "text[]",
                nullable: false,
                defaultValueSql: "'{}'");

            // Records from before this keep the stages their scheme has today. The schemas are created
            // in order, so the table is there; on a new database there are no records to fill.
            migrationBuilder.Sql(
                """
                DO $$ BEGIN
                IF to_regclass('portals.schemes') IS NOT NULL THEN
                    UPDATE scheduling.portal_records r SET stages = s.stages
                    FROM scheduling.audits a JOIN portals.schemes s ON s.code = a.scheme_code
                    WHERE a.id = r.audit_id;
                END IF;
                END $$;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "stages",
                schema: "scheduling",
                table: "portal_records");
        }
    }
}
