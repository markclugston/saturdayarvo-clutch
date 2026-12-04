using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Clutch.API.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Asset names become unique per owner unless they differ only by letter case, held by their
    /// upper-case key as <see cref="NameKeys"/> did for mortgages. Existing names are kept; the
    /// index fails to create if two already clash.
    /// </summary>
    public partial class AssetNameKeys : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "NameKey",
                table: "Assets",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true,
                collation: "Latin1_General_100_BIN2");

            // EXEC compiles the statement only when reached, after the column exists.
            var update = $"UPDATE [Assets] SET [NameKey] = {CategoryNameKey.BackfilledKey};";
            migrationBuilder.Sql($"EXEC(N'{update.Replace("'", "''", System.StringComparison.Ordinal)}');");

            migrationBuilder.AlterColumn<string>(
                name: "NameKey",
                table: "Assets",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: false,
                collation: "Latin1_General_100_BIN2",
                oldClrType: typeof(string),
                oldType: "nvarchar(100)",
                oldMaxLength: 100,
                oldNullable: true,
                oldCollation: "Latin1_General_100_BIN2");

            migrationBuilder.CreateIndex(
                name: "IX_Assets_OwnerUserId_NameKey",
                table: "Assets",
                columns: new[] { "OwnerUserId", "NameKey" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Assets_OwnerUserId_NameKey",
                table: "Assets");

            migrationBuilder.DropColumn(
                name: "NameKey",
                table: "Assets");
        }
    }
}
