using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Clutch.API.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Mortgage and CSV file configuration names become unique unless they differ only by letter
    /// case, as category names did in <see cref="CategoryNameKey"/>: uniqueness moves from the
    /// name to its upper-case key. Existing names are kept.
    /// </summary>
    public partial class NameKeys : Migration
    {
        private static readonly string[] Tables = ["Mortgages", "CsvFileConfigurations"];

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            foreach (var table in Tables)
            {
                migrationBuilder.AddColumn<string>(
                    name: "NameKey",
                    table: table,
                    type: "nvarchar(100)",
                    maxLength: 100,
                    nullable: true,
                    collation: "Latin1_General_100_BIN2");

                // Every row, the seeded system configuration among them. A generated script can
                // compile this in the batch that adds the column; EXEC compiles it only when
                // reached.
                var update = $"UPDATE [{table}] SET [NameKey] = {CategoryNameKey.BackfilledKey};";
                migrationBuilder.Sql($"EXEC(N'{update.Replace("'", "''", System.StringComparison.Ordinal)}');");

                migrationBuilder.AlterColumn<string>(
                    name: "NameKey",
                    table: table,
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
                    name: $"IX_{table}_OwnerUserId_NameKey",
                    table: table,
                    columns: new[] { "OwnerUserId", "NameKey" },
                    unique: true);

                migrationBuilder.DropIndex(
                    name: $"IX_{table}_OwnerUserId_Name",
                    table: table);
            }
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Both old indexes first, so that names only this version allows stop the rollback
            // before it changes anything. Rename one of each such pair, then roll back again.
            foreach (var table in Tables)
            {
                migrationBuilder.CreateIndex(
                    name: $"IX_{table}_OwnerUserId_Name",
                    table: table,
                    columns: new[] { "OwnerUserId", "Name" },
                    unique: true);
            }

            foreach (var table in Tables)
            {
                migrationBuilder.DropIndex(
                    name: $"IX_{table}_OwnerUserId_NameKey",
                    table: table);

                migrationBuilder.DropColumn(
                    name: "NameKey",
                    table: table);
            }
        }
    }
}
