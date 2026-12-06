using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Clutch.API.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    /// <summary>
    /// Adds each expense account's own ordered descriptions. Existing expense accounts start with none;
    /// Down drops the table, so every expense description is lost.
    /// </summary>
    public partial class AssetExpenseAccountDescriptions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AssetExpenseAccountDescriptions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AssetExpenseAccountId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Description = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    DescriptionKey = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false, collation: "Latin1_General_100_BIN2"),
                    Position = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AssetExpenseAccountDescriptions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AssetExpenseAccountDescriptions_AssetExpenseAccounts_AssetExpenseAccountId",
                        column: x => x.AssetExpenseAccountId,
                        principalTable: "AssetExpenseAccounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AssetExpenseAccountDescriptions_AssetExpenseAccountId_DescriptionKey",
                table: "AssetExpenseAccountDescriptions",
                columns: new[] { "AssetExpenseAccountId", "DescriptionKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AssetExpenseAccountDescriptions_AssetExpenseAccountId_Position",
                table: "AssetExpenseAccountDescriptions",
                columns: new[] { "AssetExpenseAccountId", "Position" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AssetExpenseAccountDescriptions");
        }
    }
}
