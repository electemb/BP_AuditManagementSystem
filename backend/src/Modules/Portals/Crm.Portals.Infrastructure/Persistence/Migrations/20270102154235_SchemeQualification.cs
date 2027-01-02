using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Crm.Portals.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SchemeQualification : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "qualification",
                schema: "portals",
                table: "schemes",
                type: "character varying(200)",
                maxLength: 200,
                nullable: false,
                defaultValue: "");

            // The schemes the catalogue started with. Others are set up by an Admin.
            migrationBuilder.Sql(
                """
                UPDATE portals.schemes SET qualification = 'Registered social compliance auditor' WHERE code = 'SMETA';
                UPDATE portals.schemes SET qualification = 'Approved FEM verifier' WHERE code = 'HIGG';
                UPDATE portals.schemes SET qualification = 'Approved verifier' WHERE code = 'SLCP';
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "qualification",
                schema: "portals",
                table: "schemes");
        }
    }
}
