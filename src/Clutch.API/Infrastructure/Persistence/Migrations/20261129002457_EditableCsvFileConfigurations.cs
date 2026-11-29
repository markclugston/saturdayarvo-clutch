using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Clutch.API.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Renames "import setting" to "CSV file configuration" in place and adds the version column.
    /// Nothing is dropped and recreated except check constraints, so no data moves.
    /// </summary>
    public partial class EditableCsvFileConfigurations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // A column named by a check constraint cannot be renamed, so these are added again below.
            migrationBuilder.DropCheckConstraint(
                name: "CK_ImportReviews_ImportSettingSource",
                table: "ImportReviews");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ImportSettings_NonBlankName",
                table: "ImportSettings");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ImportSettings_SchemaVersion",
                table: "ImportSettings");

            migrationBuilder.RenameTable(
                name: "ImportSettings",
                newName: "CsvFileConfigurations");

            migrationBuilder.RenameColumn(
                name: "SettingsJson",
                table: "CsvFileConfigurations",
                newName: "MappingJson");

            RenameConstraint(migrationBuilder, "PK_ImportSettings", "PK_CsvFileConfigurations");

            RenameConstraint(
                migrationBuilder,
                "FK_ImportSettings_AspNetUsers_OwnerUserId",
                "FK_CsvFileConfigurations_AspNetUsers_OwnerUserId");

            migrationBuilder.RenameIndex(
                name: "IX_ImportSettings_OwnerUserId_Name",
                table: "CsvFileConfigurations",
                newName: "IX_CsvFileConfigurations_OwnerUserId_Name");

            migrationBuilder.RenameColumn(
                name: "ImportSettingId",
                table: "Accounts",
                newName: "CsvFileConfigurationId");

            migrationBuilder.RenameIndex(
                name: "IX_Accounts_ImportSettingId",
                table: "Accounts",
                newName: "IX_Accounts_CsvFileConfigurationId");

            RenameConstraint(
                migrationBuilder,
                "FK_Accounts_ImportSettings_ImportSettingId",
                "FK_Accounts_CsvFileConfigurations_CsvFileConfigurationId");

            migrationBuilder.RenameColumn(
                name: "ImportSettingId",
                table: "ImportReviews",
                newName: "CsvFileConfigurationId");

            migrationBuilder.RenameColumn(
                name: "NewImportSettingName",
                table: "ImportReviews",
                newName: "NewCsvFileConfigurationName");

            migrationBuilder.AddCheckConstraint(
                name: "CK_CsvFileConfigurations_NonBlankName",
                table: "CsvFileConfigurations",
                sql: "LEN(LTRIM(RTRIM([Name]))) > 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_CsvFileConfigurations_SchemaVersion",
                table: "CsvFileConfigurations",
                sql: "[SchemaVersion] > 0");

            AddSourceCheck(
                migrationBuilder,
                "CK_ImportReviews_CsvFileConfigurationSource",
                "[CsvFileConfigurationId] IS NULL OR [NewCsvFileConfigurationName] IS NULL");

            migrationBuilder.AddColumn<int>(
                name: "Version",
                table: "CsvFileConfigurations",
                type: "int",
                nullable: false,
                defaultValue: 1);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Updates made by this version are kept; only the version numbers are lost.
            migrationBuilder.DropColumn(
                name: "Version",
                table: "CsvFileConfigurations");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ImportReviews_CsvFileConfigurationSource",
                table: "ImportReviews");

            migrationBuilder.DropCheckConstraint(
                name: "CK_CsvFileConfigurations_NonBlankName",
                table: "CsvFileConfigurations");

            migrationBuilder.DropCheckConstraint(
                name: "CK_CsvFileConfigurations_SchemaVersion",
                table: "CsvFileConfigurations");

            migrationBuilder.RenameColumn(
                name: "NewCsvFileConfigurationName",
                table: "ImportReviews",
                newName: "NewImportSettingName");

            migrationBuilder.RenameColumn(
                name: "CsvFileConfigurationId",
                table: "ImportReviews",
                newName: "ImportSettingId");

            RenameConstraint(
                migrationBuilder,
                "FK_Accounts_CsvFileConfigurations_CsvFileConfigurationId",
                "FK_Accounts_ImportSettings_ImportSettingId");

            migrationBuilder.RenameIndex(
                name: "IX_Accounts_CsvFileConfigurationId",
                table: "Accounts",
                newName: "IX_Accounts_ImportSettingId");

            migrationBuilder.RenameColumn(
                name: "CsvFileConfigurationId",
                table: "Accounts",
                newName: "ImportSettingId");

            migrationBuilder.RenameIndex(
                name: "IX_CsvFileConfigurations_OwnerUserId_Name",
                table: "CsvFileConfigurations",
                newName: "IX_ImportSettings_OwnerUserId_Name");

            RenameConstraint(
                migrationBuilder,
                "FK_CsvFileConfigurations_AspNetUsers_OwnerUserId",
                "FK_ImportSettings_AspNetUsers_OwnerUserId");

            RenameConstraint(migrationBuilder, "PK_CsvFileConfigurations", "PK_ImportSettings");

            migrationBuilder.RenameColumn(
                name: "MappingJson",
                table: "CsvFileConfigurations",
                newName: "SettingsJson");

            migrationBuilder.RenameTable(
                name: "CsvFileConfigurations",
                newName: "ImportSettings");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ImportSettings_NonBlankName",
                table: "ImportSettings",
                sql: "LEN(LTRIM(RTRIM([Name]))) > 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ImportSettings_SchemaVersion",
                table: "ImportSettings",
                sql: "[SchemaVersion] > 0");

            AddSourceCheck(
                migrationBuilder,
                "CK_ImportReviews_ImportSettingSource",
                "[ImportSettingId] IS NULL OR [NewImportSettingName] IS NULL");
        }

        // MigrationBuilder renames tables, columns and indexes, but not keys.
        private static void RenameConstraint(MigrationBuilder migrationBuilder, string name, string newName) =>
            migrationBuilder.Sql($"EXEC sp_rename N'[dbo].[{name}]', N'{newName}', N'OBJECT';");

        // A generated script runs in one batch, which SQL Server compiles before the columns are
        // renamed. EXEC compiles this check on the existing table only when it is reached.
        private static void AddSourceCheck(MigrationBuilder migrationBuilder, string name, string condition) =>
            migrationBuilder.Sql(
                $"EXEC(N'ALTER TABLE [ImportReviews] ADD CONSTRAINT [{name}] CHECK ({condition});');");
    }
}
