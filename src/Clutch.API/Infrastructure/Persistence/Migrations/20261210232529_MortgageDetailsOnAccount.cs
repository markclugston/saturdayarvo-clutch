using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Clutch.API.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class MortgageDetailsOnAccount : Migration
    {
        // The mortgage kept for an account is its earliest created one; the rest are discarded.
        private const string KeptMortgages = """
            SELECT [Id], [AccountId], [OpeningBalance], [DisbursalDate], [Duration], [PaymentFrequency],
                ROW_NUMBER() OVER (PARTITION BY [AccountId] ORDER BY [CreatedAtUtc], [Id]) AS [Position]
            FROM [Mortgages]
            WHERE [AccountId] IS NOT NULL
            """;

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Step 1: the new columns.
            migrationBuilder.AddColumn<DateOnly>(
                name: "MortgageDisbursalDate",
                table: "Accounts",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "MortgageDuration",
                table: "Accounts",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "MortgageOpeningBalance",
                table: "Accounts",
                type: "decimal(19,2)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "MortgagePaymentFrequency",
                table: "Accounts",
                type: "varchar(20)",
                unicode: false,
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "MortgageVersion",
                table: "Accounts",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<Guid>(
                name: "AccountId",
                table: "MortgageInterestRateChanges",
                type: "uniqueidentifier",
                nullable: true);

            // Steps 2 and 3: copy each kept mortgage's values to its account.
            Exec(migrationBuilder, $"""
                WITH [Kept] AS ({KeptMortgages})
                UPDATE [account] SET
                    [account].[MortgageOpeningBalance] = [kept].[OpeningBalance],
                    [account].[MortgageDisbursalDate] = [kept].[DisbursalDate],
                    [account].[MortgageDuration] = [kept].[Duration],
                    [account].[MortgagePaymentFrequency] = [kept].[PaymentFrequency],
                    [account].[MortgageVersion] = 1
                FROM [Accounts] AS [account]
                INNER JOIN [Kept] AS [kept] ON [kept].[AccountId] = [account].[Id]
                WHERE [kept].[Position] = 1;
                """);

            // Step 4: the kept mortgages' rate changes move to the account; every other one goes.
            Exec(migrationBuilder, $"""
                WITH [Kept] AS ({KeptMortgages})
                UPDATE [change] SET [change].[AccountId] = [kept].[AccountId]
                FROM [MortgageInterestRateChanges] AS [change]
                INNER JOIN [Kept] AS [kept] ON [kept].[Id] = [change].[MortgageId]
                WHERE [kept].[Position] = 1;
                """);
            Exec(migrationBuilder, "DELETE FROM [MortgageInterestRateChanges] WHERE [AccountId] IS NULL;");

            // Step 5: one audit row per discarded mortgage (rows are only added, never changed).
            Exec(migrationBuilder, $"""
                WITH [Ranked] AS (
                    SELECT [Id], [Name], [OwnerUserId], [AccountId],
                        ROW_NUMBER() OVER (PARTITION BY [AccountId] ORDER BY [CreatedAtUtc], [Id]) AS [Position]
                    FROM [Mortgages])
                INSERT INTO [Audit] ([Id], [ActingUserId], [OccurredAtUtc], [EventCode], [Description])
                SELECT NEWID(), [ranked].[OwnerUserId], SYSDATETIMEOFFSET(), 'MortgageDiscard',
                    N'Mortgage ' + [ranked].[Name] + N' (' + LOWER(CAST([ranked].[Id] AS nvarchar(36))) + N') was discarded: '
                    + CASE WHEN [ranked].[AccountId] IS NULL THEN N'it had no account.'
                        ELSE N'account ' + LOWER(CAST([ranked].[AccountId] AS nvarchar(36))) + N' kept mortgage '
                            + LOWER(CAST([kept].[Id] AS nvarchar(36))) + N'.' END
                FROM [Ranked] AS [ranked]
                LEFT JOIN [Ranked] AS [kept]
                    ON [kept].[AccountId] = [ranked].[AccountId] AND [kept].[Position] = 1
                WHERE [ranked].[AccountId] IS NULL OR [ranked].[Position] > 1;
                """);

            // Step 6: the final shape.
            migrationBuilder.DropForeignKey(
                name: "FK_MortgageInterestRateChanges_Mortgages_MortgageId",
                table: "MortgageInterestRateChanges");

            migrationBuilder.DropIndex(
                name: "IX_MortgageInterestRateChanges_MortgageId_EffectiveDate",
                table: "MortgageInterestRateChanges");

            migrationBuilder.DropColumn(
                name: "MortgageId",
                table: "MortgageInterestRateChanges");

            migrationBuilder.AlterColumn<Guid>(
                name: "AccountId",
                table: "MortgageInterestRateChanges",
                type: "uniqueidentifier",
                nullable: false,
                oldClrType: typeof(Guid),
                oldType: "uniqueidentifier",
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_MortgageInterestRateChanges_AccountId_EffectiveDate",
                table: "MortgageInterestRateChanges",
                columns: new[] { "AccountId", "EffectiveDate" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_MortgageInterestRateChanges_Accounts_AccountId",
                table: "MortgageInterestRateChanges",
                column: "AccountId",
                principalTable: "Accounts",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddCheckConstraint(
                name: "CK_Accounts_MortgageDetailsAllOrNone",
                table: "Accounts",
                sql: "([MortgageOpeningBalance] IS NULL AND [MortgageDisbursalDate] IS NULL AND [MortgageDuration] IS NULL AND [MortgagePaymentFrequency] IS NULL) OR ([MortgageOpeningBalance] IS NOT NULL AND [MortgageDisbursalDate] IS NOT NULL AND [MortgageDuration] IS NOT NULL AND [MortgagePaymentFrequency] IS NOT NULL)");

            migrationBuilder.DropTable(
                name: "Mortgages");
        }

        /// <summary>
        /// Rollback: restores the Mortgages table with one mortgage per account that has details, and
        /// moves the rate changes back. Mortgages discarded by Up are not restorable here; restore them
        /// from the pre-deploy backup.
        /// </summary>
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Mortgages",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AccountId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    DisbursalDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Duration = table.Column<int>(type: "int", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false, collation: "Latin1_General_100_CI_AS"),
                    NameKey = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false, collation: "Latin1_General_100_BIN2"),
                    OpeningBalance = table.Column<decimal>(type: "decimal(19,2)", nullable: false),
                    OwnerUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    PaymentFrequency = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false),
                    Version = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Mortgages", x => x.Id);
                    table.CheckConstraint("CK_Mortgages_NonBlankName", "LEN(LTRIM(RTRIM([Name]))) > 0");
                    table.ForeignKey(
                        name: "FK_Mortgages_Accounts_AccountId",
                        column: x => x.AccountId,
                        principalTable: "Accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_Mortgages_AspNetUsers_OwnerUserId",
                        column: x => x.OwnerUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Mortgages_AccountId",
                table: "Mortgages",
                column: "AccountId");

            migrationBuilder.CreateIndex(
                name: "IX_Mortgages_OwnerUserId_CreatedAtUtc",
                table: "Mortgages",
                columns: new[] { "OwnerUserId", "CreatedAtUtc" });

            // One mortgage per account with details. The name is the account description cut to
            // 100 characters; when two of an owner's names clash, the account id is appended.
            Exec(migrationBuilder, """
                INSERT INTO [Mortgages] ([Id], [AccountId], [CreatedAtUtc], [DisbursalDate], [Duration],
                    [Name], [NameKey], [OpeningBalance], [OwnerUserId], [PaymentFrequency], [Version])
                SELECT NEWID(), [Id], SYSDATETIMEOFFSET(), [MortgageDisbursalDate], [MortgageDuration],
                    LEFT(LTRIM(RTRIM([Description])), 100), N'', [MortgageOpeningBalance], [OwnerUserId],
                    [MortgagePaymentFrequency], 1
                FROM [Accounts]
                WHERE [MortgageOpeningBalance] IS NOT NULL AND [OwnerUserId] IS NOT NULL;
                """);
            Exec(migrationBuilder, $"UPDATE [Mortgages] SET [NameKey] = {CategoryNameKey.BackfilledKey};");
            Exec(migrationBuilder, """
                WITH [Clashes] AS (
                    SELECT [Id], [AccountId],
                        ROW_NUMBER() OVER (PARTITION BY [OwnerUserId], [NameKey] ORDER BY [AccountId]) AS [Position]
                    FROM [Mortgages])
                UPDATE [mortgage] SET [mortgage].[Name] = LEFT([mortgage].[Name], 63) + N' ' + LOWER(CAST([mortgage].[AccountId] AS nvarchar(36)))
                FROM [Mortgages] AS [mortgage]
                INNER JOIN [Clashes] AS [clash] ON [clash].[Id] = [mortgage].[Id]
                WHERE [clash].[Position] > 1;
                """);
            Exec(migrationBuilder, $"UPDATE [Mortgages] SET [NameKey] = {CategoryNameKey.BackfilledKey};");

            migrationBuilder.CreateIndex(
                name: "IX_Mortgages_OwnerUserId_NameKey",
                table: "Mortgages",
                columns: new[] { "OwnerUserId", "NameKey" },
                unique: true);

            migrationBuilder.DropForeignKey(
                name: "FK_MortgageInterestRateChanges_Accounts_AccountId",
                table: "MortgageInterestRateChanges");

            migrationBuilder.DropIndex(
                name: "IX_MortgageInterestRateChanges_AccountId_EffectiveDate",
                table: "MortgageInterestRateChanges");

            migrationBuilder.AddColumn<Guid>(
                name: "MortgageId",
                table: "MortgageInterestRateChanges",
                type: "uniqueidentifier",
                nullable: true);

            Exec(migrationBuilder, """
                UPDATE [change] SET [change].[MortgageId] = [mortgage].[Id]
                FROM [MortgageInterestRateChanges] AS [change]
                INNER JOIN [Mortgages] AS [mortgage] ON [mortgage].[AccountId] = [change].[AccountId];
                """);
            Exec(migrationBuilder, "DELETE FROM [MortgageInterestRateChanges] WHERE [MortgageId] IS NULL;");

            migrationBuilder.DropColumn(
                name: "AccountId",
                table: "MortgageInterestRateChanges");

            migrationBuilder.AlterColumn<Guid>(
                name: "MortgageId",
                table: "MortgageInterestRateChanges",
                type: "uniqueidentifier",
                nullable: false,
                oldClrType: typeof(Guid),
                oldType: "uniqueidentifier",
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_MortgageInterestRateChanges_MortgageId_EffectiveDate",
                table: "MortgageInterestRateChanges",
                columns: new[] { "MortgageId", "EffectiveDate" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_MortgageInterestRateChanges_Mortgages_MortgageId",
                table: "MortgageInterestRateChanges",
                column: "MortgageId",
                principalTable: "Mortgages",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.DropCheckConstraint(
                name: "CK_Accounts_MortgageDetailsAllOrNone",
                table: "Accounts");

            migrationBuilder.DropColumn(
                name: "MortgageDisbursalDate",
                table: "Accounts");

            migrationBuilder.DropColumn(
                name: "MortgageDuration",
                table: "Accounts");

            migrationBuilder.DropColumn(
                name: "MortgageOpeningBalance",
                table: "Accounts");

            migrationBuilder.DropColumn(
                name: "MortgagePaymentFrequency",
                table: "Accounts");

            migrationBuilder.DropColumn(
                name: "MortgageVersion",
                table: "Accounts");
        }

        // A generated script can compile a statement in the batch that adds its columns. EXEC
        // compiles it only when it is reached.
        private static void Exec(MigrationBuilder migrationBuilder, string sql) =>
            migrationBuilder.Sql($"EXEC(N'{sql.Replace("'", "''", StringComparison.Ordinal)}');");
    }
}
