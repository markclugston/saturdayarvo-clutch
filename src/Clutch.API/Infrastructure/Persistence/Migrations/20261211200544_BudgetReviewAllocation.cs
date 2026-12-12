using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Clutch.API.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class BudgetReviewAllocation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "CategoryNodeId",
                table: "Transactions",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "CategoryBudgets",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CategoryNodeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CategoryBudgets", x => x.Id);
                    table.CheckConstraint("CK_CategoryBudgets_NonNegativeAmount", "[Amount] >= 0");
                    table.ForeignKey(
                        name: "FK_CategoryBudgets_CategoryNodes_CategoryNodeId",
                        column: x => x.CategoryNodeId,
                        principalTable: "CategoryNodes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Transactions_CategoryNodeId",
                table: "Transactions",
                column: "CategoryNodeId");

            migrationBuilder.CreateIndex(
                name: "IX_CategoryBudgets_CategoryNodeId",
                table: "CategoryBudgets",
                column: "CategoryNodeId",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Transactions_CategoryNodes_CategoryNodeId",
                table: "Transactions",
                column: "CategoryNodeId",
                principalTable: "CategoryNodes",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Transactions_CategoryNodes_CategoryNodeId",
                table: "Transactions");

            migrationBuilder.DropTable(
                name: "CategoryBudgets");

            migrationBuilder.DropIndex(
                name: "IX_Transactions_CategoryNodeId",
                table: "Transactions");

            migrationBuilder.DropColumn(
                name: "CategoryNodeId",
                table: "Transactions");
        }
    }
}
