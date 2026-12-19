using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BillingApp.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class Phase5ReportIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_Payments_PaymentDate",
                table: "Payments",
                column: "PaymentDate");

            migrationBuilder.CreateIndex(
                name: "IX_Payments_ReversedAtUtc",
                table: "Payments",
                column: "ReversedAtUtc");

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_Status_InvoiceDate",
                table: "Invoices",
                columns: new[] { "Status", "InvoiceDate" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Payments_PaymentDate",
                table: "Payments");

            migrationBuilder.DropIndex(
                name: "IX_Payments_ReversedAtUtc",
                table: "Payments");

            migrationBuilder.DropIndex(
                name: "IX_Invoices_Status_InvoiceDate",
                table: "Invoices");
        }
    }
}
