using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Crm.Portals.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SchemeReviewRequired : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "review_required",
                schema: "portals",
                table: "schemes",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            // Schemes need a review unless they say otherwise. SLCP does not.
            migrationBuilder.Sql("UPDATE portals.schemes SET review_required = FALSE WHERE code = 'SLCP';");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "review_required",
                schema: "portals",
                table: "schemes");
        }
    }
}
