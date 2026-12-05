using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Clutch.API.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// An asset's cash flow rules: two optional account links and its income descriptions. Additive,
    /// with no backfill. Down loses the stored rules, on which nothing else depends.
    /// </summary>
    public partial class AssetCashFlowRules : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "ExpenseAccountId",
                table: "Assets",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "IncomeAccountId",
                table: "Assets",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "AssetIncomeDescriptions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AssetId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Description = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    DescriptionKey = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false, collation: "Latin1_General_100_BIN2"),
                    Position = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AssetIncomeDescriptions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AssetIncomeDescriptions_Assets_AssetId",
                        column: x => x.AssetId,
                        principalTable: "Assets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Assets_ExpenseAccountId",
                table: "Assets",
                column: "ExpenseAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_Assets_IncomeAccountId",
                table: "Assets",
                column: "IncomeAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_AssetIncomeDescriptions_AssetId_DescriptionKey",
                table: "AssetIncomeDescriptions",
                columns: new[] { "AssetId", "DescriptionKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AssetIncomeDescriptions_AssetId_Position",
                table: "AssetIncomeDescriptions",
                columns: new[] { "AssetId", "Position" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Assets_Accounts_ExpenseAccountId",
                table: "Assets",
                column: "ExpenseAccountId",
                principalTable: "Accounts",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_Assets_Accounts_IncomeAccountId",
                table: "Assets",
                column: "IncomeAccountId",
                principalTable: "Accounts",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Assets_Accounts_ExpenseAccountId",
                table: "Assets");

            migrationBuilder.DropForeignKey(
                name: "FK_Assets_Accounts_IncomeAccountId",
                table: "Assets");

            migrationBuilder.DropTable(
                name: "AssetIncomeDescriptions");

            migrationBuilder.DropIndex(
                name: "IX_Assets_ExpenseAccountId",
                table: "Assets");

            migrationBuilder.DropIndex(
                name: "IX_Assets_IncomeAccountId",
                table: "Assets");

            migrationBuilder.DropColumn(
                name: "ExpenseAccountId",
                table: "Assets");

            migrationBuilder.DropColumn(
                name: "IncomeAccountId",
                table: "Assets");
        }
    }
}
