using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Clutch.API.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CategorisationEngineIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Transactions_CategoryNodeId",
                table: "Transactions");

            migrationBuilder.CreateIndex(
                name: "IX_Transactions_Batch",
                table: "Transactions",
                columns: new[] { "AccountId", "TransactionDate", "Id" },
                descending: new[] { false, true, true },
                filter: "[DescriptionKey] IS NOT NULL")
                .Annotation("SqlServer:Include", new[] { "AllocationSource", "AutomaticStage", "CategoryNodeId" });

            migrationBuilder.CreateIndex(
                name: "IX_Transactions_CategoryNodeId",
                table: "Transactions",
                column: "CategoryNodeId")
                .Annotation("SqlServer:Include", new[] { "AllocationSource" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Transactions_Batch",
                table: "Transactions");

            migrationBuilder.DropIndex(
                name: "IX_Transactions_CategoryNodeId",
                table: "Transactions");

            migrationBuilder.CreateIndex(
                name: "IX_Transactions_CategoryNodeId",
                table: "Transactions",
                column: "CategoryNodeId");
        }
    }
}
