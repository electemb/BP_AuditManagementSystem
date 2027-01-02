using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Crm.Portals.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SchemePortalStages : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "late_after_days",
                schema: "portals",
                table: "schemes",
                type: "integer",
                nullable: false,
                defaultValue: 7);

            migrationBuilder.AddColumn<List<string>>(
                name: "stages",
                schema: "portals",
                table: "schemes",
                type: "text[]",
                nullable: false,
                defaultValueSql: "'{}'");

            migrationBuilder.AddColumn<bool>(
                name: "stores_report",
                schema: "portals",
                table: "schemes",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            // The schemes the catalogue started with. Others are set up by an Admin.
            migrationBuilder.Sql(
                """
                UPDATE portals.schemes SET stages = ARRAY['Reference created', 'Audit in portal', 'Draft report', 'Published'], late_after_days = 5, stores_report = TRUE WHERE code = 'SMETA';
                UPDATE portals.schemes SET stages = ARRAY['Module shared', 'Verification started', 'Verification submitted', 'Verified'] WHERE code = 'HIGG';
                UPDATE portals.schemes SET stages = ARRAY['Data shared', 'Verification', 'Verified'] WHERE code = 'SLCP';
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "late_after_days",
                schema: "portals",
                table: "schemes");

            migrationBuilder.DropColumn(
                name: "stages",
                schema: "portals",
                table: "schemes");

            migrationBuilder.DropColumn(
                name: "stores_report",
                schema: "portals",
                table: "schemes");
        }
    }
}
