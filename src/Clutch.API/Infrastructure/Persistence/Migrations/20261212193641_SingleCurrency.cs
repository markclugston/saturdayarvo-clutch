using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Clutch.API.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SingleCurrency : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Assets_SupportedCurrency",
                table: "Assets");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Accounts_SupportedCurrency",
                table: "Accounts");

            migrationBuilder.DropColumn(
                name: "CurrencyCode",
                table: "Assets");

            migrationBuilder.DropColumn(
                name: "CurrencyCode",
                table: "Accounts");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // The original codes are gone: every row reads AUD after a rollback (restore a backup to
            // recover them). AUD also satisfies the checks re-added below.
            migrationBuilder.AddColumn<string>(
                name: "CurrencyCode",
                table: "Assets",
                type: "nvarchar(3)",
                maxLength: 3,
                nullable: false,
                defaultValue: "AUD");

            migrationBuilder.AddColumn<string>(
                name: "CurrencyCode",
                table: "Accounts",
                type: "varchar(3)",
                unicode: false,
                maxLength: 3,
                nullable: false,
                defaultValue: "AUD");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Assets_SupportedCurrency",
                table: "Assets",
                sql: "[CurrencyCode] IN ('AUD', 'CAD', 'EUR', 'GBP', 'HKD', 'INR', 'JPY', 'NZD', 'SGD', 'USD')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Accounts_SupportedCurrency",
                table: "Accounts",
                sql: "[CurrencyCode] IN ('AUD', 'CAD', 'EUR', 'GBP', 'HKD', 'INR', 'JPY', 'NZD', 'SGD', 'USD')");
        }
    }
}
