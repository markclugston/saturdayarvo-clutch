using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Clutch.API.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class NamedImportSettings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ImportSettings",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OwnerUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false, collation: "Latin1_General_100_CI_AS"),
                    SchemaVersion = table.Column<int>(type: "int", nullable: false),
                    SettingsJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ImportSettings", x => x.Id);
                    table.CheckConstraint("CK_ImportSettings_NonBlankName", "LEN(LTRIM(RTRIM([Name]))) > 0");
                    table.CheckConstraint("CK_ImportSettings_SchemaVersion", "[SchemaVersion] > 0");
                    table.ForeignKey(
                        name: "FK_ImportSettings_AspNetUsers_OwnerUserId",
                        column: x => x.OwnerUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ImportSettings_OwnerUserId_Name",
                table: "ImportSettings",
                columns: new[] { "OwnerUserId", "Name" },
                unique: true);

            migrationBuilder.InsertData(
                table: "ImportSettings",
                columns: new[] { "Id", "CreatedAtUtc", "Name", "OwnerUserId", "SchemaVersion", "SettingsJson" },
                values: new object[] { new Guid("6f0d8c0e-2b1a-4c55-9d53-0a6b4f0b7a11"), new DateTimeOffset(new DateTime(2026, 11, 29, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Bankwest", null, 1, "{\"dateColumn\":2,\"descriptionColumn\":3,\"dateFormat\":\"dd/MM/yyyy\",\"amountMode\":\"SeparateIncomingOutgoing\",\"signedAmountColumn\":null,\"incomingAmountColumn\":6,\"outgoingAmountColumn\":5,\"amountColumn\":null,\"directionColumn\":null,\"incomingSign\":null,\"incomingDirectionValue\":null,\"outgoingDirectionValue\":null,\"numberFormat\":\"dot-decimal-comma-grouping\",\"balanceColumn\":7}" });

            migrationBuilder.AddColumn<Guid>(
                name: "ImportSettingId",
                table: "Accounts",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Accounts_ImportSettingId",
                table: "Accounts",
                column: "ImportSettingId");

            migrationBuilder.AddForeignKey(
                name: "FK_Accounts_ImportSettings_ImportSettingId",
                table: "Accounts",
                column: "ImportSettingId",
                principalTable: "ImportSettings",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddColumn<Guid>(
                name: "ImportSettingId",
                table: "ImportReviews",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "NewImportSettingName",
                table: "ImportReviews",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_ImportReviews_ImportSettingSource",
                table: "ImportReviews",
                sql: "[ImportSettingId] IS NULL OR [NewImportSettingName] IS NULL");

            // Settings saved against accounts are discarded, with no backfill (FR-016).
            migrationBuilder.DropTable(
                name: "AccountImportSettings");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Accounts_ImportSettings_ImportSettingId",
                table: "Accounts");

            migrationBuilder.DropTable(
                name: "ImportSettings");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ImportReviews_ImportSettingSource",
                table: "ImportReviews");

            migrationBuilder.DropIndex(
                name: "IX_Accounts_ImportSettingId",
                table: "Accounts");

            migrationBuilder.DropColumn(
                name: "ImportSettingId",
                table: "ImportReviews");

            migrationBuilder.DropColumn(
                name: "NewImportSettingName",
                table: "ImportReviews");

            migrationBuilder.DropColumn(
                name: "ImportSettingId",
                table: "Accounts");

            migrationBuilder.CreateTable(
                name: "AccountImportSettings",
                columns: table => new
                {
                    AccountId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SavedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    SchemaVersion = table.Column<int>(type: "int", nullable: false),
                    SettingsJson = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AccountImportSettings", x => x.AccountId);
                    table.CheckConstraint("CK_AccountImportSettings_SchemaVersion", "[SchemaVersion] > 0");
                    table.ForeignKey(
                        name: "FK_AccountImportSettings_Accounts_AccountId",
                        column: x => x.AccountId,
                        principalTable: "Accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });
        }
    }
}
