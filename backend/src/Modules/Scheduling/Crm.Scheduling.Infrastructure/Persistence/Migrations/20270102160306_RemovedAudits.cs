using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Crm.Scheduling.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RemovedAudits : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "removed_audits",
                schema: "scheduling",
                columns: table => new
                {
                    proforma_id = table.Column<Guid>(type: "uuid", nullable: false),
                    number = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    removed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_removed_audits", x => x.proforma_id);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "removed_audits",
                schema: "scheduling");
        }
    }
}
