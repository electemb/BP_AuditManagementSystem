using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Crm.Portals.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SchemeSeverities : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "severities",
                schema: "portals",
                table: "schemes",
                type: "jsonb",
                nullable: true);

            // The schemes the catalogue started with. Others are set up by an Admin.
            migrationBuilder.Sql(
                """
                UPDATE portals.schemes SET severities = '[{"Name":"Business critical","Days":14},{"Name":"Critical","Days":30},{"Name":"Major","Days":60},{"Name":"Minor","Days":90}]' WHERE code = 'SMETA';
                UPDATE portals.schemes SET severities = '[{"Name":"Major","Days":45},{"Name":"Minor","Days":90}]' WHERE code = 'HIGG';
                UPDATE portals.schemes SET severities = '[{"Name":"Major","Days":60},{"Name":"Minor","Days":90}]' WHERE code = 'SLCP';
                UPDATE portals.schemes SET severities = '[]' WHERE severities IS NULL;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "severities",
                schema: "portals",
                table: "schemes");
        }
    }
}
