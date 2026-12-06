using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Clutch.API.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Replaces an asset's two account links and its descriptions with two ordered lists of accounts,
    /// each income account holding its own descriptions. Up drops descriptions past the fifth and any
    /// on an asset with no income account; Down keeps only the first entry of each list.
    /// </summary>
    public partial class AssetMultipleAccounts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AssetExpenseAccounts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AssetId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AccountId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Position = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AssetExpenseAccounts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AssetExpenseAccounts_Accounts_AccountId",
                        column: x => x.AccountId,
                        principalTable: "Accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_AssetExpenseAccounts_Assets_AssetId",
                        column: x => x.AssetId,
                        principalTable: "Assets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AssetIncomeAccounts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AssetId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AccountId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Position = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AssetIncomeAccounts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AssetIncomeAccounts_Accounts_AccountId",
                        column: x => x.AccountId,
                        principalTable: "Accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_AssetIncomeAccounts_Assets_AssetId",
                        column: x => x.AssetId,
                        principalTable: "Assets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AssetIncomeAccountDescriptions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AssetIncomeAccountId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Description = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    DescriptionKey = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false, collation: "Latin1_General_100_BIN2"),
                    Position = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AssetIncomeAccountDescriptions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AssetIncomeAccountDescriptions_AssetIncomeAccounts_AssetIncomeAccountId",
                        column: x => x.AssetIncomeAccountId,
                        principalTable: "AssetIncomeAccounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AssetExpenseAccounts_AccountId",
                table: "AssetExpenseAccounts",
                column: "AccountId");

            migrationBuilder.CreateIndex(
                name: "IX_AssetExpenseAccounts_AssetId_AccountId",
                table: "AssetExpenseAccounts",
                columns: new[] { "AssetId", "AccountId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AssetExpenseAccounts_AssetId_Position",
                table: "AssetExpenseAccounts",
                columns: new[] { "AssetId", "Position" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AssetIncomeAccountDescriptions_AssetIncomeAccountId_DescriptionKey",
                table: "AssetIncomeAccountDescriptions",
                columns: new[] { "AssetIncomeAccountId", "DescriptionKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AssetIncomeAccountDescriptions_AssetIncomeAccountId_Position",
                table: "AssetIncomeAccountDescriptions",
                columns: new[] { "AssetIncomeAccountId", "Position" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AssetIncomeAccounts_AccountId",
                table: "AssetIncomeAccounts",
                column: "AccountId");

            migrationBuilder.CreateIndex(
                name: "IX_AssetIncomeAccounts_AssetId_AccountId",
                table: "AssetIncomeAccounts",
                columns: new[] { "AssetId", "AccountId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AssetIncomeAccounts_AssetId_Position",
                table: "AssetIncomeAccounts",
                columns: new[] { "AssetId", "Position" },
                unique: true);

            // Carried over once (FR-013): each link becomes the first entry of its list, and an income
            // link keeps its first 5 descriptions. Other descriptions are dropped with their table.
            migrationBuilder.Sql(
                """
                INSERT INTO AssetIncomeAccounts (Id, AssetId, AccountId, Position)
                SELECT NEWID(), Id, IncomeAccountId, 0
                FROM Assets
                WHERE IncomeAccountId IS NOT NULL;

                INSERT INTO AssetIncomeAccountDescriptions
                    (Id, AssetIncomeAccountId, Description, DescriptionKey, Position)
                SELECT NEWID(), entry.Id, ranked.Description, ranked.DescriptionKey, ranked.Ranking - 1
                FROM (
                    SELECT AssetId, Description, DescriptionKey,
                        ROW_NUMBER() OVER (PARTITION BY AssetId ORDER BY Position) AS Ranking
                    FROM AssetIncomeDescriptions
                ) AS ranked
                INNER JOIN AssetIncomeAccounts AS entry ON entry.AssetId = ranked.AssetId
                WHERE ranked.Ranking <= 5;

                INSERT INTO AssetExpenseAccounts (Id, AssetId, AccountId, Position)
                SELECT NEWID(), Id, ExpenseAccountId, 0
                FROM Assets
                WHERE ExpenseAccountId IS NOT NULL;
                """);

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

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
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

            // Lossy: only the first entry of each list, with its descriptions, fits the old shape.
            migrationBuilder.Sql(
                """
                UPDATE asset
                SET IncomeAccountId = entry.AccountId
                FROM Assets AS asset
                INNER JOIN AssetIncomeAccounts AS entry ON entry.AssetId = asset.Id AND entry.Position = 0;

                UPDATE asset
                SET ExpenseAccountId = entry.AccountId
                FROM Assets AS asset
                INNER JOIN AssetExpenseAccounts AS entry ON entry.AssetId = asset.Id AND entry.Position = 0;

                INSERT INTO AssetIncomeDescriptions (Id, AssetId, Description, DescriptionKey, Position)
                SELECT NEWID(), entry.AssetId, item.Description, item.DescriptionKey, item.Position
                FROM AssetIncomeAccountDescriptions AS item
                INNER JOIN AssetIncomeAccounts AS entry ON entry.Id = item.AssetIncomeAccountId
                WHERE entry.Position = 0;
                """);

            migrationBuilder.DropTable(
                name: "AssetExpenseAccounts");

            migrationBuilder.DropTable(
                name: "AssetIncomeAccountDescriptions");

            migrationBuilder.DropTable(
                name: "AssetIncomeAccounts");
        }
    }
}
