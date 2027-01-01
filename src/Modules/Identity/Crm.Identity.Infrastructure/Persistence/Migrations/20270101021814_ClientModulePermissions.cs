using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Crm.Identity.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// The role seed only applies to a role when it is first created, so databases that already
    /// have the system roles receive the grants added with the clients module here. On a new
    /// database the roles do not exist yet, nothing is inserted, and the seed supplies them.
    /// </summary>
    public partial class ClientModulePermissions : Migration
    {
        private static readonly (string Role, string Permission)[] Grants =
        [
            ("ADMIN", "leads.create"), ("ADMIN", "leads.update"), ("ADMIN", "leads.delete"),
            ("ADMIN", "enrollment.create"), ("ADMIN", "enrollment.delete"),
            ("SALES & MARKETING", "leads.delete"), ("SALES & MARKETING", "enrollment.delete"),
            ("OPERATIONS", "enrollment.kyc.verify"),
        ];

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            foreach (var (role, permission) in Grants)
            {
                migrationBuilder.Sql(
                    $"""
                    INSERT INTO identity.role_permissions (role_id, permission, scope)
                    SELECT id, '{permission}', 'All' FROM identity.roles WHERE normalized_name = '{role}'
                    ON CONFLICT (role_id, permission) DO NOTHING;
                    """);
            }
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            foreach (var (role, permission) in Grants)
            {
                migrationBuilder.Sql(
                    $"""
                    DELETE FROM identity.role_permissions
                    WHERE permission = '{permission}'
                      AND role_id IN (SELECT id FROM identity.roles WHERE normalized_name = '{role}');
                    """);
            }
        }
    }
}
