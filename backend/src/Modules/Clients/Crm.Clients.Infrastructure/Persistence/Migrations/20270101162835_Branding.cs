using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Crm.Clients.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Branding : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "app_name",
                schema: "crm",
                table: "business_profile",
                type: "character varying(60)",
                maxLength: 60,
                nullable: false,
                defaultValue: "Audit CRM");

            migrationBuilder.AddColumn<Guid>(
                name: "logo_file_id",
                schema: "crm",
                table: "business_profile",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "logo_file_name",
                schema: "crm",
                table: "business_profile",
                type: "character varying(260)",
                maxLength: 260,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "app_name",
                schema: "crm",
                table: "business_profile");

            migrationBuilder.DropColumn(
                name: "logo_file_id",
                schema: "crm",
                table: "business_profile");

            migrationBuilder.DropColumn(
                name: "logo_file_name",
                schema: "crm",
                table: "business_profile");
        }
    }
}
