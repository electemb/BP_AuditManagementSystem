using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Crm.Portals.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialPortals : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "portals");

            migrationBuilder.CreateTable(
                name: "schemes",
                schema: "portals",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    portal_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    portal_url = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    facility_id_label = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    status = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    sort_order = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_schemes", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_schemes_code",
                schema: "portals",
                table: "schemes",
                column: "code",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "schemes",
                schema: "portals");
        }
    }
}
