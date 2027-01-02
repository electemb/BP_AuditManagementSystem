using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Crm.Clients.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Billing : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "bank_accounts",
                schema: "crm",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    bank_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    account_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    account_number = table.Column<string>(type: "character varying(34)", maxLength: 34, nullable: false),
                    ifsc = table.Column<string>(type: "character varying(11)", maxLength: 11, nullable: true),
                    swift = table.Column<string>(type: "character varying(11)", maxLength: 11, nullable: true),
                    currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_bank_accounts", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "proformas",
                schema: "crm",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    number = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    agreement_id = table.Column<Guid>(type: "uuid", nullable: false),
                    quotation_id = table.Column<Guid>(type: "uuid", nullable: false),
                    company_id = table.Column<Guid>(type: "uuid", nullable: false),
                    client_legal_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    facility_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    scheme_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    total_amount = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: false),
                    advance_percent = table.Column<int>(type: "integer", nullable: false),
                    amount = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: false),
                    issued_on = table.Column<DateOnly>(type: "date", nullable: false),
                    due_on = table.Column<DateOnly>(type: "date", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_proformas", x => x.id);
                    table.ForeignKey(
                        name: "fk_proformas_agreements_agreement_id",
                        column: x => x.agreement_id,
                        principalSchema: "crm",
                        principalTable: "agreements",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_proformas_companies_company_id",
                        column: x => x.company_id,
                        principalSchema: "crm",
                        principalTable: "companies",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_proformas_quotations_quotation_id",
                        column: x => x.quotation_id,
                        principalSchema: "crm",
                        principalTable: "quotations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "credit_exceptions",
                schema: "crm",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    proforma_id = table.Column<Guid>(type: "uuid", nullable: false),
                    amount = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: false),
                    reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    pay_by = table.Column<DateOnly>(type: "date", nullable: false),
                    file_id = table.Column<Guid>(type: "uuid", nullable: true),
                    file_name = table.Column<string>(type: "character varying(260)", maxLength: 260, nullable: true),
                    approved_by = table.Column<Guid>(type: "uuid", nullable: false),
                    approved_on = table.Column<DateOnly>(type: "date", nullable: false),
                    approved_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_credit_exceptions", x => x.id);
                    table.ForeignKey(
                        name: "fk_credit_exceptions_proformas_proforma_id",
                        column: x => x.proforma_id,
                        principalSchema: "crm",
                        principalTable: "proformas",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "payments",
                schema: "crm",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    number = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    proforma_id = table.Column<Guid>(type: "uuid", nullable: false),
                    company_id = table.Column<Guid>(type: "uuid", nullable: false),
                    amount = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: false),
                    currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    received_on = table.Column<DateOnly>(type: "date", nullable: false),
                    mode = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    reference = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    bank_account = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    advice_file_id = table.Column<Guid>(type: "uuid", nullable: true),
                    advice_file_name = table.Column<string>(type: "character varying(260)", maxLength: 260, nullable: true),
                    recorded_by = table.Column<Guid>(type: "uuid", nullable: false),
                    recorded_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_payments", x => x.id);
                    table.ForeignKey(
                        name: "fk_payments_proformas_proforma_id",
                        column: x => x.proforma_id,
                        principalSchema: "crm",
                        principalTable: "proformas",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_credit_exceptions_proforma_id",
                schema: "crm",
                table: "credit_exceptions",
                column: "proforma_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_payments_company_id",
                schema: "crm",
                table: "payments",
                column: "company_id");

            migrationBuilder.CreateIndex(
                name: "ix_payments_number",
                schema: "crm",
                table: "payments",
                column: "number",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_payments_proforma_id",
                schema: "crm",
                table: "payments",
                column: "proforma_id");

            migrationBuilder.CreateIndex(
                name: "ix_payments_reference",
                schema: "crm",
                table: "payments",
                column: "reference");

            migrationBuilder.CreateIndex(
                name: "ix_proformas_agreement_id",
                schema: "crm",
                table: "proformas",
                column: "agreement_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_proformas_company_id",
                schema: "crm",
                table: "proformas",
                column: "company_id");

            migrationBuilder.CreateIndex(
                name: "ix_proformas_number",
                schema: "crm",
                table: "proformas",
                column: "number",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_proformas_quotation_id",
                schema: "crm",
                table: "proformas",
                column: "quotation_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "bank_accounts",
                schema: "crm");

            migrationBuilder.DropTable(
                name: "credit_exceptions",
                schema: "crm");

            migrationBuilder.DropTable(
                name: "payments",
                schema: "crm");

            migrationBuilder.DropTable(
                name: "proformas",
                schema: "crm");
        }
    }
}
