using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Clutch.API.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CertainMatchConfidence : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "AutomaticConfidence",
                table: "Transactions",
                type: "decimal(5,4)",
                precision: 5,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "AgeRuleCheckedOn",
                table: "CategorisationStates",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "RelearnRevision",
                table: "CategorisationStates",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.AddColumn<bool>(
                name: "RunIsRelearn",
                table: "CategorisationStates",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "CategorisationRelearns",
                columns: table => new
                {
                    OwnerUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    RelearnId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    State = table.Column<string>(type: "varchar(16)", unicode: false, maxLength: 16, nullable: false),
                    Phase = table.Column<string>(type: "varchar(16)", unicode: false, maxLength: 16, nullable: true),
                    MlSkipped = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    Done = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    Total = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    Skipped = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    RequestedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    StartedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    HeartbeatAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    CancelRequestedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    EndedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ResumeAfterDate = table.Column<DateOnly>(type: "date", nullable: true),
                    ResumeAfterId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CategorisationRelearns", x => x.OwnerUserId);
                    table.CheckConstraint("CK_CategorisationRelearns_Phase", "[Phase] IS NULL OR [Phase] IN ('Relearning', 'Checking', 'Reallocating')");
                    table.CheckConstraint("CK_CategorisationRelearns_State", "[State] IN ('Waiting', 'Running', 'Cancelling', 'Completed', 'Cancelled', 'Failed')");
                    table.ForeignKey(
                        name: "FK_CategorisationRelearns_AspNetUsers_OwnerUserId",
                        column: x => x.OwnerUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            // Release work (FR-030, OPS-001): stage 1 and 2 allocations are certain by definition. Stage 3
            // rows stay null until their release rescoring; no confidence shows for them until then.
            migrationBuilder.Sql(
                "UPDATE [Transactions] SET [AutomaticConfidence] = 1.0000 "
                + "WHERE [AllocationSource] = 'Automatic' AND [AutomaticStage] IN ('Exact', 'Merchant')");

            // Every user's transactions are decided again under the certainty rule, and stage 3 retrains
            // on its new features and rescores (SC-005).
            migrationBuilder.Sql(
                "INSERT INTO [CategorisationWorkItems] ([OwnerUserId], [Kind], [CreatedAtUtc], [FailedAttempts]) "
                + "SELECT [OwnerUserId], 'All', SYSDATETIMEOFFSET(), 0 FROM [CategorisationStates]");
            migrationBuilder.Sql("UPDATE [CategorisationStates] SET [ScoringPending] = 1");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Transactions_AutomaticConfidence",
                table: "Transactions",
                sql: "[AutomaticConfidence] IS NULL OR ([AutomaticConfidence] >= 0 AND [AutomaticConfidence] <= 1 AND [AllocationSource] IS NOT NULL AND [AllocationSource] = 'Automatic')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CategorisationRelearns");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Transactions_AutomaticConfidence",
                table: "Transactions");

            migrationBuilder.DropColumn(
                name: "AutomaticConfidence",
                table: "Transactions");

            migrationBuilder.DropColumn(
                name: "AgeRuleCheckedOn",
                table: "CategorisationStates");

            migrationBuilder.DropColumn(
                name: "RelearnRevision",
                table: "CategorisationStates");

            migrationBuilder.DropColumn(
                name: "RunIsRelearn",
                table: "CategorisationStates");
        }
    }
}
