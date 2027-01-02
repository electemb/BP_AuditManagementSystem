using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Crm.Identity.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Records are no longer deleted through a permission of their own, and Admin no longer
    /// creates leads or enrollments. The role seed only applies to a role when it is first
    /// created, so databases that already have the system roles lose those grants here.
    /// </summary>
    public partial class RemoveDeletePermissions : Migration
    {
        private static readonly string[] Retired = ["leads.delete", "enrollment.delete", "quotation.delete"];

        private static readonly string[] NoLongerAdmin = ["leads.create", "leads.update", "enrollment.create"];

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                $"DELETE FROM identity.role_permissions WHERE permission IN ({List(Retired)});");

            migrationBuilder.Sql(
                $"""
                DELETE FROM identity.role_permissions
                WHERE permission IN ({List(NoLongerAdmin)})
                  AND role_id IN (SELECT id FROM identity.roles WHERE normalized_name = 'ADMIN');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // The removed permissions no longer exist in the application, so there is nothing to restore.
        }

        private static string List(string[] permissions) => string.Join(", ", permissions.Select(p => $"'{p}'"));
    }
}
