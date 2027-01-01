using System;
using System.Text.Json;
using Crm.Auditors.Domain;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Crm.Auditors.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class EmploymentCvAndConduct : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "type",
                schema: "auditors",
                table: "auditors",
                newName: "employment");

            // An employee is full time. An external auditor from a firm is on contract; the others are freelancers.
            migrationBuilder.Sql(
                """
                UPDATE auditors.auditors SET employment = CASE
                    WHEN employment = 'Internal' THEN 'FullTime'
                    WHEN firm_id IS NOT NULL THEN 'Contract'
                    ELSE 'Freelancer' END;
                """);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "conduct_accepted_at",
                schema: "auditors",
                table: "auditors",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "conduct_version",
                schema: "auditors",
                table: "auditors",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "contract_from",
                schema: "auditors",
                table: "auditors",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "contract_to",
                schema: "auditors",
                table: "auditors",
                type: "date",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "codes_of_conduct",
                schema: "auditors",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    version = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    in_force_from = table.Column<DateOnly>(type: "date", nullable: false),
                    published_by = table.Column<Guid>(type: "uuid", nullable: true),
                    published_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    sections = table.Column<string>(type: "jsonb", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_codes_of_conduct", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "cv_entries",
                schema: "auditors",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    auditor_id = table.Column<Guid>(type: "uuid", nullable: false),
                    kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    organisation = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    level = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    reference = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    year = table.Column<int>(type: "integer", nullable: true),
                    from = table.Column<DateOnly>(type: "date", nullable: true),
                    to = table.Column<DateOnly>(type: "date", nullable: true),
                    hours = table.Column<decimal>(type: "numeric(7,1)", precision: 7, scale: 1, nullable: true),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    file_id = table.Column<Guid>(type: "uuid", nullable: true),
                    file_name = table.Column<string>(type: "character varying(260)", maxLength: 260, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_cv_entries", x => x.id);
                    table.ForeignKey(
                        name: "fk_cv_entries_auditors_auditor_id",
                        column: x => x.auditor_id,
                        principalSchema: "auditors",
                        principalTable: "auditors",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "past_audits",
                schema: "auditors",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    auditor_id = table.Column<Guid>(type: "uuid", nullable: false),
                    client = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    scheme_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    audited_on = table.Column<DateOnly>(type: "date", nullable: false),
                    man_days = table.Column<int>(type: "integer", nullable: false),
                    role = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    proof_file_id = table.Column<Guid>(type: "uuid", nullable: true),
                    proof_file_name = table.Column<string>(type: "character varying(260)", maxLength: 260, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_past_audits", x => x.id);
                    table.ForeignKey(
                        name: "fk_past_audits_auditors_auditor_id",
                        column: x => x.auditor_id,
                        principalSchema: "auditors",
                        principalTable: "auditors",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_codes_of_conduct_version",
                schema: "auditors",
                table: "codes_of_conduct",
                column: "version",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_cv_entries_auditor_id",
                schema: "auditors",
                table: "cv_entries",
                column: "auditor_id");

            migrationBuilder.CreateIndex(
                name: "ix_past_audits_auditor_id",
                schema: "auditors",
                table: "past_audits",
                column: "auditor_id");

            // The version the system starts with: draft wording for the business to replace.
            migrationBuilder.InsertData(
                schema: "auditors",
                table: "codes_of_conduct",
                columns: ["id", "version", "in_force_from", "published_by", "published_at", "sections"],
                values: new object[]
                {
                    new Guid("019f0000-0000-7000-8000-000000000001"),
                    CodeOfConduct.FirstVersion,
                    new DateOnly(2027, 1, 1),
                    null,
                    new DateTimeOffset(2027, 1, 1, 0, 0, 0, TimeSpan.Zero),
                    JsonSerializer.Serialize(CodeOfConduct.Draft),
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "codes_of_conduct",
                schema: "auditors");

            migrationBuilder.DropTable(
                name: "cv_entries",
                schema: "auditors");

            migrationBuilder.DropTable(
                name: "past_audits",
                schema: "auditors");

            migrationBuilder.DropColumn(
                name: "conduct_accepted_at",
                schema: "auditors",
                table: "auditors");

            migrationBuilder.DropColumn(
                name: "conduct_version",
                schema: "auditors",
                table: "auditors");

            migrationBuilder.DropColumn(
                name: "contract_from",
                schema: "auditors",
                table: "auditors");

            migrationBuilder.DropColumn(
                name: "contract_to",
                schema: "auditors",
                table: "auditors");

            migrationBuilder.RenameColumn(
                name: "employment",
                schema: "auditors",
                table: "auditors",
                newName: "type");

            migrationBuilder.Sql(
                "UPDATE auditors.auditors SET type = CASE WHEN type = 'FullTime' THEN 'Internal' ELSE 'External' END;");
        }
    }
}
