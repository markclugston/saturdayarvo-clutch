using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Clutch.API.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RemoveImportNumberFormat : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.UpdateData(
                table: "CsvFileConfigurations",
                keyColumn: "Id",
                keyValue: new Guid("6f0d8c0e-2b1a-4c55-9d53-0a6b4f0b7a11"),
                column: "MappingJson",
                value: "{\"dateColumn\":2,\"descriptionColumn\":3,\"dateFormat\":\"dd/MM/yyyy\",\"amountMode\":\"SeparateIncomingOutgoing\",\"signedAmountColumn\":null,\"incomingAmountColumn\":6,\"outgoingAmountColumn\":5,\"amountColumn\":null,\"directionColumn\":null,\"incomingSign\":null,\"incomingDirectionValue\":null,\"outgoingDirectionValue\":null,\"balanceColumn\":7}");

            // Lax JSON_MODIFY with NULL deletes the key and leaves the rest of the text unchanged.
            migrationBuilder.Sql(
                "UPDATE CsvFileConfigurations SET MappingJson = JSON_MODIFY(MappingJson, '$.numberFormat', NULL) " +
                // CASE, as SQL Server may otherwise read invalid JSON before ISJSON rules it out.
                "WHERE CASE WHEN ISJSON(MappingJson) = 1 THEN JSON_VALUE(MappingJson, '$.numberFormat') END IS NOT NULL;");

            // A system name is reserved, so a user's own configuration of that name is renamed first, to the
            // first of "(yours)", "(yours 2)", "(yours 3)" and so on that its owner does not already have.
            migrationBuilder.Sql(
                """
                UPDATE mine SET Name = free.Name, NameKey = UPPER(free.Name), Version = mine.Version + 1
                FROM CsvFileConfigurations AS mine
                CROSS APPLY (
                    SELECT TOP (1) candidate.Name
                    FROM (
                        SELECT TOP (1000) ROW_NUMBER() OVER (ORDER BY (SELECT NULL)) AS Number
                        FROM sys.all_objects) AS numbers
                    CROSS APPLY (
                        SELECT CASE numbers.Number WHEN 1 THEN N'Macquarie Bank (yours)'
                            ELSE CONCAT(N'Macquarie Bank (yours ', numbers.Number, N')') END AS Name) AS candidate
                    WHERE NOT EXISTS (
                        SELECT 1 FROM CsvFileConfigurations AS other
                        WHERE other.OwnerUserId = mine.OwnerUserId AND other.NameKey = UPPER(candidate.Name))
                    ORDER BY numbers.Number) AS free
                WHERE mine.OwnerUserId IS NOT NULL AND mine.NameKey = N'MACQUARIE BANK';
                """);

            migrationBuilder.InsertData(
                table: "CsvFileConfigurations",
                columns: ["Id", "CreatedAtUtc", "MappingJson", "Name", "NameKey", "OwnerUserId", "SchemaVersion", "Version"],
                values: new object[]
                {
                    new Guid("b3a1f4d2-7c8e-4a19-9f26-5d0e8b7c2a43"),
                    new DateTimeOffset(new DateTime(2026, 12, 5, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)),
                    "{\"dateColumn\":0,\"descriptionColumn\":1,\"dateFormat\":\"dd MMM yyyy\",\"amountMode\":\"SeparateIncomingOutgoing\",\"signedAmountColumn\":null,\"incomingAmountColumn\":8,\"outgoingAmountColumn\":7,\"amountColumn\":null,\"directionColumn\":null,\"incomingSign\":null,\"incomingDirectionValue\":null,\"outgoingDirectionValue\":null,\"balanceColumn\":9}",
                    "Macquarie Bank",
                    "MACQUARIE BANK",
                    null,
                    1,
                    1,
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Accounts that remember it lose the selection. A renamed user configuration keeps its new name.
            migrationBuilder.DeleteData(
                table: "CsvFileConfigurations",
                keyColumn: "Id",
                keyValue: new Guid("b3a1f4d2-7c8e-4a19-9f26-5d0e8b7c2a43"));

            migrationBuilder.UpdateData(
                table: "CsvFileConfigurations",
                keyColumn: "Id",
                keyValue: new Guid("6f0d8c0e-2b1a-4c55-9d53-0a6b4f0b7a11"),
                column: "MappingJson",
                value: "{\"dateColumn\":2,\"descriptionColumn\":3,\"dateFormat\":\"dd/MM/yyyy\",\"amountMode\":\"SeparateIncomingOutgoing\",\"signedAmountColumn\":null,\"incomingAmountColumn\":6,\"outgoingAmountColumn\":5,\"amountColumn\":null,\"directionColumn\":null,\"incomingSign\":null,\"incomingDirectionValue\":null,\"outgoingDirectionValue\":null,\"numberFormat\":\"dot-decimal-comma-grouping\",\"balanceColumn\":7}");

            // Earlier code requires a number format. Lossy: the one removed cannot be recovered.
            migrationBuilder.Sql(
                "UPDATE CsvFileConfigurations SET MappingJson = JSON_MODIFY(MappingJson, '$.numberFormat', 'dot-decimal-comma-grouping') " +
                "WHERE CASE WHEN ISJSON(MappingJson) = 1 " +
                "THEN CASE WHEN JSON_VALUE(MappingJson, '$.numberFormat') IS NULL THEN 1 END END = 1;");
        }
    }
}
