using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Clutch.API.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Sibling category names become unique unless they differ only by letter case: uniqueness
    /// moves from the name, compared by the database collation, to its upper-case key compared byte
    /// for byte. Existing names are kept.
    /// </summary>
    public partial class CategoryNameKey : Migration
    {
        /// <summary>
        /// The key of an existing name of up to 100 characters, as the domain would write it.
        /// Raised one character at a time, keeping the three that SQL Server would raise to a
        /// character the domain tells apart: the dotless i (U+0131), and the iota and upsilon with
        /// dialytika and tonos (U+0390, U+03B0).
        /// </summary>
        public const string BackfilledKey = """
            (SELECT STRING_AGG(
                    CASE WHEN UNICODE([Character]) IN (305, 912, 944) THEN [Character]
                        ELSE UPPER([Character] COLLATE Latin1_General_100_CI_AS) COLLATE Latin1_General_100_BIN2
                    END, N'') WITHIN GROUP (ORDER BY [Position])
                FROM (SELECT [Position], SUBSTRING([Name] COLLATE Latin1_General_100_BIN2, [Position], 1) AS [Character]
                    FROM (SELECT TOP (100) CAST(ROW_NUMBER() OVER (ORDER BY (SELECT NULL)) AS int) AS [Position]
                        FROM sys.all_objects) AS [Positions]
                    WHERE [Position] <= DATALENGTH([Name]) / 2) AS [Characters])
            """;

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "NameKey",
                table: "CategoryNodes",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true,
                collation: "Latin1_General_100_BIN2");

            // A generated script can compile this in the batch that adds the column. EXEC compiles
            // it only when it is reached.
            var update = $"UPDATE [CategoryNodes] SET [NameKey] = {BackfilledKey};";
            migrationBuilder.Sql($"EXEC(N'{update.Replace("'", "''", StringComparison.Ordinal)}');");

            migrationBuilder.AlterColumn<string>(
                name: "NameKey",
                table: "CategoryNodes",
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
                name: "IX_CategoryNodes_OwnerUserId_ParentId_NameKey",
                table: "CategoryNodes",
                columns: new[] { "OwnerUserId", "ParentId", "NameKey" },
                unique: true);

            migrationBuilder.DropIndex(
                name: "IX_CategoryNodes_OwnerUserId_ParentId_Name",
                table: "CategoryNodes");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // First, so that siblings only this version allows stop the rollback before it changes
            // anything. Rename one of each such pair, then roll back again.
            migrationBuilder.CreateIndex(
                name: "IX_CategoryNodes_OwnerUserId_ParentId_Name",
                table: "CategoryNodes",
                columns: new[] { "OwnerUserId", "ParentId", "Name" },
                unique: true);

            migrationBuilder.DropIndex(
                name: "IX_CategoryNodes_OwnerUserId_ParentId_NameKey",
                table: "CategoryNodes");

            migrationBuilder.DropColumn(
                name: "NameKey",
                table: "CategoryNodes");
        }
    }
}
