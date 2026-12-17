using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Clutch.API.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CategorisationEngine : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "AllocationDecidedAtUtc",
                table: "Transactions",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AllocationSource",
                table: "Transactions",
                type: "varchar(16)",
                unicode: false,
                maxLength: 16,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "AllocationVersion",
                table: "Transactions",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "AutomaticStage",
                table: "Transactions",
                type: "varchar(16)",
                unicode: false,
                maxLength: 16,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DescriptionKey",
                table: "Transactions",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true,
                collation: "Latin1_General_100_BIN2");

            migrationBuilder.AddColumn<string>(
                name: "MerchantKey",
                table: "Transactions",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true,
                collation: "Latin1_General_100_BIN2");

            migrationBuilder.AddColumn<int>(
                name: "MerchantRulesVersion",
                table: "Transactions",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "CategorisationModels",
                columns: table => new
                {
                    OwnerUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    Model = table.Column<byte[]>(type: "varbinary(max)", nullable: false),
                    FormatVersion = table.Column<int>(type: "int", nullable: false),
                    ModelVersion = table.Column<int>(type: "int", nullable: false),
                    TrainedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    SignalsRevision = table.Column<long>(type: "bigint", nullable: false),
                    ApplyThreshold = table.Column<decimal>(type: "decimal(3,2)", precision: 3, scale: 2, nullable: false),
                    CrossCheckedPrecision = table.Column<decimal>(type: "decimal(5,4)", precision: 5, scale: 4, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CategorisationModels", x => x.OwnerUserId);
                    table.CheckConstraint("CK_CategorisationModels_ApplyThreshold", "[ApplyThreshold] >= 0.90 AND [ApplyThreshold] <= 0.99");
                    table.CheckConstraint("CK_CategorisationModels_CrossCheckedPrecision", "[CrossCheckedPrecision] >= 0.97");
                    table.ForeignKey(
                        name: "FK_CategorisationModels_AspNetUsers_OwnerUserId",
                        column: x => x.OwnerUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "CategorisationStates",
                columns: table => new
                {
                    OwnerUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    SignalsRevision = table.Column<long>(type: "bigint", nullable: false),
                    LastSignalChangeAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    MlSignalsRevision = table.Column<long>(type: "bigint", nullable: false),
                    ManualActionsRevision = table.Column<long>(type: "bigint", nullable: false),
                    MlManualActionsRevision = table.Column<long>(type: "bigint", nullable: false),
                    ScoringPending = table.Column<bool>(type: "bit", nullable: false),
                    Stage3FailedAttempts = table.Column<int>(type: "int", nullable: false),
                    Stage3RetryNotBeforeUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    LastOverdueCompletedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    RunId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RunIsOverdue = table.Column<bool>(type: "bit", nullable: false),
                    RunIncludesStage3 = table.Column<bool>(type: "bit", nullable: false),
                    RunWorkItemId = table.Column<long>(type: "bigint", nullable: true),
                    ViewRevision = table.Column<long>(type: "bigint", nullable: false),
                    ViewChangesPending = table.Column<bool>(type: "bit", nullable: false),
                    RunLeaseExpiresAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CategorisationStates", x => x.OwnerUserId);
                    table.ForeignKey(
                        name: "FK_CategorisationStates_AspNetUsers_OwnerUserId",
                        column: x => x.OwnerUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "CategorisationWorkItems",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    OwnerUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    Kind = table.Column<string>(type: "varchar(16)", unicode: false, maxLength: 16, nullable: false),
                    Direction = table.Column<string>(type: "varchar(16)", unicode: false, maxLength: 16, nullable: true),
                    DescriptionKey = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true, collation: "Latin1_General_100_BIN2"),
                    MerchantKey = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true, collation: "Latin1_General_100_BIN2"),
                    AccountId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ResumeAfterDate = table.Column<DateOnly>(type: "date", nullable: true),
                    ResumeAfterId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    FailedAttempts = table.Column<int>(type: "int", nullable: false),
                    RetryNotBeforeUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CategorisationWorkItems", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CategorisationWorkItems_AspNetUsers_OwnerUserId",
                        column: x => x.OwnerUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Transactions_AllocationSource",
                table: "Transactions",
                columns: new[] { "AccountId", "AllocationSource" })
                .Annotation("SqlServer:Include", new[] { "CategoryNodeId", "TransactionDate", "AllocationVersion", "AllocationDecidedAtUtc", "MerchantRulesVersion" });

            migrationBuilder.CreateIndex(
                name: "IX_Transactions_DescriptionKey",
                table: "Transactions",
                columns: new[] { "AccountId", "DescriptionKey", "Direction" })
                .Annotation("SqlServer:Include", new[] { "CategoryNodeId", "AllocationSource", "AllocationDecidedAtUtc", "TransactionDate" });

            migrationBuilder.CreateIndex(
                name: "IX_Transactions_MerchantKey",
                table: "Transactions",
                columns: new[] { "AccountId", "MerchantKey", "Direction" },
                filter: "[MerchantKey] IS NOT NULL")
                .Annotation("SqlServer:Include", new[] { "CategoryNodeId", "AllocationSource", "AllocationDecidedAtUtc", "TransactionDate", "DescriptionKey" });

            migrationBuilder.AddCheckConstraint(
                name: "CK_Transactions_AllocationSource",
                table: "Transactions",
                sql: "[AllocationSource] IN ('Manual', 'Automatic')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Transactions_AllocationSourceHasCategory",
                table: "Transactions",
                sql: "[AllocationSource] IS NULL OR [CategoryNodeId] IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Transactions_AutomaticStage",
                table: "Transactions",
                sql: "([AutomaticStage] IS NULL AND ([AllocationSource] IS NULL OR [AllocationSource] <> 'Automatic')) OR ([AutomaticStage] IS NOT NULL AND [AutomaticStage] IN ('Exact', 'Merchant', 'Ml') AND [AllocationSource] IS NOT NULL AND [AllocationSource] = 'Automatic')");

            migrationBuilder.CreateIndex(
                name: "IX_CategorisationWorkItems_OwnerUserId_Id",
                table: "CategorisationWorkItems",
                columns: new[] { "OwnerUserId", "Id" });

            // Release backfill (spec 074 FR-065). Every existing allocation is the user's own; keys and
            // decision times, which SQL cannot compute, are filled by CategorisationBackfill.
            migrationBuilder.Sql(
                "UPDATE [Transactions] SET [AllocationSource] = 'Manual' WHERE [CategoryNodeId] IS NOT NULL;");
            migrationBuilder.Sql(
                """
                INSERT INTO [CategorisationStates] ([OwnerUserId], [SignalsRevision], [LastSignalChangeAtUtc],
                    [MlSignalsRevision], [ManualActionsRevision], [MlManualActionsRevision], [ScoringPending],
                    [Stage3FailedAttempts], [RunIsOverdue], [RunIncludesStage3], [ViewRevision], [ViewChangesPending])
                SELECT DISTINCT [OwnerUserId], 1, SYSUTCDATETIME(), 0, 0, 0, 0, 0, 0, 0, 0, 0
                FROM [Accounts] WHERE [OwnerUserId] IS NOT NULL;
                """);
            migrationBuilder.Sql(
                """
                INSERT INTO [CategorisationWorkItems] ([OwnerUserId], [Kind], [CreatedAtUtc], [FailedAttempts])
                SELECT [OwnerUserId], 'All', SYSUTCDATETIME(), 0 FROM [CategorisationStates];
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CategorisationModels");

            migrationBuilder.DropTable(
                name: "CategorisationStates");

            migrationBuilder.DropTable(
                name: "CategorisationWorkItems");

            migrationBuilder.DropIndex(
                name: "IX_Transactions_AllocationSource",
                table: "Transactions");

            migrationBuilder.DropIndex(
                name: "IX_Transactions_DescriptionKey",
                table: "Transactions");

            migrationBuilder.DropIndex(
                name: "IX_Transactions_MerchantKey",
                table: "Transactions");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Transactions_AllocationSource",
                table: "Transactions");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Transactions_AllocationSourceHasCategory",
                table: "Transactions");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Transactions_AutomaticStage",
                table: "Transactions");

            migrationBuilder.DropColumn(
                name: "AllocationDecidedAtUtc",
                table: "Transactions");

            migrationBuilder.DropColumn(
                name: "AllocationSource",
                table: "Transactions");

            migrationBuilder.DropColumn(
                name: "AllocationVersion",
                table: "Transactions");

            migrationBuilder.DropColumn(
                name: "AutomaticStage",
                table: "Transactions");

            migrationBuilder.DropColumn(
                name: "DescriptionKey",
                table: "Transactions");

            migrationBuilder.DropColumn(
                name: "MerchantKey",
                table: "Transactions");

            migrationBuilder.DropColumn(
                name: "MerchantRulesVersion",
                table: "Transactions");
        }
    }
}
