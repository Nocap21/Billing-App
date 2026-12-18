using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BillingApp.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class Phase3DocumentCounterRowVersion : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                table: "DocumentCounters",
                type: "rowversion",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "RowVersion",
                table: "DocumentCounters");
        }
    }
}
