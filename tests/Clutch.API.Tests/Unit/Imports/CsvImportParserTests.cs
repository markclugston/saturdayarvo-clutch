using System.Text;
using Clutch.API.Application.Imports;
using Clutch.API.Domain.Imports;
using Clutch.API.Domain.Shared;
using Clutch.API.Domain.Transactions;
using Clutch.API.Infrastructure.Imports;

namespace Clutch.API.Tests.Unit.Imports;

public sealed class CsvImportParserTests
{
    private readonly CsvImportParser parser = new();

    [Fact]
    public async Task ParsesQuotedDescriptionsWithDelimitersAndEmbeddedLineBreaks()
    {
        const string csv = "Date,Description,Amount\r\n15/01/2025,\"Coffee, meeting\nwith team\",1234.50";
        var mapping = SignedAmountMapping();

        var result = await ParseAsync(csv, "AUD", mapping);

        var row = Assert.Single(result.Rows);
        Assert.Equal(new DateOnly(2025, 1, 15), row.TransactionDate);
        Assert.Equal("Coffee, meeting\nwith team", row.Description);
        Assert.Equal(1234.50m, row.Amount);
        Assert.Equal(TransactionDirection.Incoming, row.Direction);
    }

    [Fact]
    public async Task ParsesSeparateIncomingAndOutgoingColumns()
    {
        const string csv = "Date,Description,Incoming,Outgoing\n2025-01-15,Salary,2500.00,\n2025-01-16,Groceries,,45.99";
        var mapping = new ImportMapping(
            0,
            1,
            "yyyy-MM-dd",
            ImportAmountMode.SeparateIncomingOutgoing,
            IncomingAmountColumn: 2,
            OutgoingAmountColumn: 3);

        var result = await ParseAsync(csv, "AUD", mapping);

        Assert.Collection(
            result.Rows,
            row =>
            {
                Assert.Equal(2500.00m, row.Amount);
                Assert.Equal(TransactionDirection.Incoming, row.Direction);
            },
            row =>
            {
                Assert.Equal(45.99m, row.Amount);
                Assert.Equal(TransactionDirection.Outgoing, row.Direction);
            });
    }

    [Theory]
    [InlineData("-150.00", "", 150.00, TransactionDirection.Incoming)]
    [InlineData("+200.00", "", 200.00, TransactionDirection.Incoming)]
    [InlineData("", "-10.60", 10.60, TransactionDirection.Outgoing)]
    [InlineData("", "100.00", 100.00, TransactionDirection.Outgoing)]
    [InlineData("-150.00", "0", 150.00, TransactionDirection.Incoming)]
    [InlineData("-0.00", "-10.60", 10.60, TransactionDirection.Outgoing)]
    [InlineData("0.00", "", 0, TransactionDirection.Incoming)]
    [InlineData("", "0.00", 0, TransactionDirection.Outgoing)]
    [InlineData("0", "-0.00", 0, TransactionDirection.Outgoing)]
    public async Task SeparateAmountColumnsDetermineDirectionRegardlessOfSign(
        string incoming,
        string outgoing,
        decimal expectedAmount,
        TransactionDirection expectedDirection)
    {
        var csv = $"Date,Description,Incoming,Outgoing\n2025-01-15,Market,{incoming},{outgoing}";
        var result = await ParseAsync(csv, "AUD", SeparateAmountMapping());

        var row = Assert.Single(result.Rows);
        Assert.Equal(expectedAmount, row.Amount);
        Assert.Equal(expectedDirection, row.Direction);
    }

    [Theory]
    [InlineData("-1.00", "2.00")]
    [InlineData("-1.00", "-2.00")]
    [InlineData("--1.00", "")]
    public async Task SeparateAmountColumnsRejectAmbiguousOrMalformedAmounts(
        string incoming,
        string outgoing)
    {
        var csv = $"Date,Description,Incoming,Outgoing\n2025-01-15,Market,{incoming},{outgoing}";
        var exception = await Assert.ThrowsAsync<ImportValidationException>(
            () => ParseAsync(csv, "AUD", SeparateAmountMapping()));

        Assert.Equal("InvalidAmount", exception.Code);
        Assert.Equal(2, exception.RowNumber);
    }

    [Fact]
    public async Task SeparateAmountColumnsImportRowsWithNoAmountAsZero()
    {
        const string csv = "Date,Description,Incoming,Outgoing\n2025-01-01,Opening balance,,\n2025-01-15,Salary,2500.00,";

        var result = await ParseAsync(csv, "AUD", SeparateAmountMapping());

        Assert.Collection(
            result.Rows,
            row =>
            {
                Assert.Equal(2, row.SourceRowNumber);
                Assert.Equal(0m, row.Amount);
            },
            row => Assert.Equal(2500.00m, row.Amount));
    }

    [Fact]
    public async Task ParsesAmountWithMappedDirectionValues()
    {
        const string csv = "Date,Description,Amount,Type\n2025-01-15,Refund,20.00,CREDIT\n2025-01-16,Meal,9.50,DEBIT";
        var mapping = new ImportMapping(
            0,
            1,
            "yyyy-MM-dd",
            ImportAmountMode.AmountWithDirection,
            AmountColumn: 2,
            DirectionColumn: 3,
            IncomingDirectionValue: "CREDIT",
            OutgoingDirectionValue: "DEBIT");

        var result = await ParseAsync(csv, "AUD", mapping);

        Assert.Collection(
            result.Rows,
            row => Assert.Equal(TransactionDirection.Incoming, row.Direction),
            row => Assert.Equal(TransactionDirection.Outgoing, row.Direction));
    }

    [Fact]
    public async Task UsesTheSelectedCurrencyRegistryConvention()
    {
        var mapping = SignedAmountMapping("yyyy-MM-dd");
        const string quotedCsv = "Date,Description,Amount\n2025-01-15,Market,\"1.234,56\"";

        var result = await ParseAsync(quotedCsv, "EUR", mapping);

        Assert.Equal(1234.56m, Assert.Single(result.Rows).Amount);
        Assert.Equal("CLDR", result.CurrencyFormat.Reference);
        Assert.False(string.IsNullOrWhiteSpace(result.CurrencyFormat.Version));
    }

    [Theory]
    [InlineData("14-Aug-26", "dd-MMM-yy")]
    [InlineData("14-August-2026", "dd-MMMM-yyyy")]
    public async Task ReadsMonthNameDates(string date, string format)
    {
        var result = await ParseAsync($"Date,Description,Amount\n{date},A,1.00", "AUD", SignedAmountMapping(format));

        Assert.Equal(new DateOnly(2026, 8, 14), Assert.Single(result.Rows).TransactionDate);
    }

    [Theory]
    [InlineData("14/08/2026", "dd-MMM-yy")]
    [InlineData("14-Aug-26", "dd/MM/yyyy")]
    public async Task RefusesADateThatDoesNotMatchTheStoredFormat(string date, string format)
    {
        var exception = await Assert.ThrowsAsync<ImportValidationException>(
            () => ParseAsync($"Date,Description,Amount\n{date},A,1.00", "AUD", SignedAmountMapping(format)));

        Assert.Equal("InvalidDate", exception.Code);
        Assert.Equal(2, exception.RowNumber);
    }

    [Theory]
    [InlineData("d/M/yyyy", "5/3/2024", 3, 5)]
    [InlineData("M/d/yyyy", "5/3/2024", 5, 3)]
    [InlineData("dd/MM/yyyy", "05/03/2024", 3, 5)]
    public async Task SavedDateFormatsReadAsBefore(string format, string date, int month, int day)
    {
        var result = await ParseAsync($"Date,Description,Amount\n{date},A,1.00", "AUD", SignedAmountMapping(format));

        Assert.Equal(new DateOnly(2024, month, day), Assert.Single(result.Rows).TransactionDate);
    }

    [Fact]
    public void EveryCurrencyReadsASharedValueAlikeInEachOfItsFormats() =>
        Assert.All(Currency.All, currency =>
        {
            // The one value both formats could read differently needs three decimal places.
            Assert.True(currency.MinorUnits <= 2);
            Assert.All(CurrencyAmountFormatRegistry.GetFormats(currency.Code), format =>
                Assert.Equal(
                    new[] { ",", "." },
                    new[] { format.DecimalSeparator, format.GroupSeparator }.Order(StringComparer.Ordinal)));
        });

    [Theory]
    [InlineData("\"1.234,56\"", "\"-12,00\"", 1234.56, 12.00)]
    [InlineData("\"1,234.56\"", "-12.00", 1234.56, 12.00)]
    [InlineData("150", "-42", 150, 42)]
    [InlineData("\"1.234\"", "\"5,5\"", 1234, 5.5)]
    public async Task WorksOutTheNumberFormatFromTheAmounts(
        string first,
        string second,
        decimal expectedFirst,
        decimal expectedSecond)
    {
        var csv = $"Date,Description,Amount\n2025-01-15,A,{first}\n2025-01-16,B,{second}";

        var result = await ParseAsync(csv, "AUD", SignedAmountMapping("yyyy-MM-dd"));

        Assert.Equal([expectedFirst, expectedSecond], result.Rows.Select(row => row.Amount));
    }

    [Fact]
    public async Task TheBalanceColumnDecidesTheNumberFormatOfTheAmountsToo()
    {
        const string csv = "Date,Description,Amount,Balance\n2025-01-15,A,150,\"9,50\"";
        var mapping = SignedAmountMapping("yyyy-MM-dd") with { BalanceColumn = 3 };

        var result = await ParseAsync(csv, "AUD", mapping);

        Assert.Equal(9.50m, Assert.Single(result.Rows).Balance);
        Assert.Equal("comma-decimal-dot-grouping", result.CurrencyFormat.Id);
    }

    [Theory]
    [InlineData("\"1,23,4\"", "1.00", 2)]
    [InlineData("1.50", "\"1,50\"", 3)]
    public async Task RefusesTheFirstRowThatNoNumberFormatFits(string first, string second, int row)
    {
        var csv = $"Date,Description,Amount\n2025-01-15,A,{first}\n2025-01-16,B,{second}";

        var exception = await Assert.ThrowsAsync<ImportValidationException>(
            () => ParseAsync(csv, "AUD", SignedAmountMapping("yyyy-MM-dd")));

        Assert.Equal("InvalidAmount", exception.Code);
        Assert.Equal(row, exception.RowNumber);
        Assert.Equal("Amount", exception.Field);
    }

    [Fact]
    public async Task RejectsASeparatorMismatchWithoutEchoingTheSource()
    {
        const string csv = "Date;Description;Amount\n2025-01-15;Market;12.00";

        var exception = await Assert.ThrowsAsync<ImportValidationException>(
            () => ParseAsync(csv, "AUD", SignedAmountMapping("yyyy-MM-dd")));

        Assert.Equal("InvalidMapping", exception.Code);
        Assert.DoesNotContain("Market", exception.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(IncomingSign.Positive, "0.00")]
    [InlineData(IncomingSign.Negative, "-0.00")]
    public async Task ZeroSignedAmountsAreOutgoing(IncomingSign incomingSign, string amount)
    {
        var csv = $"Date,Description,Amount\n2025-01-15,Refund,{amount}";
        var mapping = SignedAmountMapping("yyyy-MM-dd") with { IncomingSign = incomingSign };

        var result = await ParseAsync(csv, "AUD", mapping);

        var row = Assert.Single(result.Rows);
        Assert.Equal(0m, row.Amount);
        Assert.Equal(TransactionDirection.Outgoing, row.Direction);
    }

    [Theory]
    [InlineData("CREDIT", TransactionDirection.Incoming)]
    [InlineData("DEBIT", TransactionDirection.Outgoing)]
    public async Task ZeroAmountWithDirectionUsesMappedDirection(string value, TransactionDirection direction)
    {
        var csv = $"Date,Description,Amount,Type\n2025-01-15,Refund,0.00,{value}";
        var mapping = new ImportMapping(
            0, 1, "yyyy-MM-dd", ImportAmountMode.AmountWithDirection,
            AmountColumn: 2, DirectionColumn: 3,
            IncomingDirectionValue: "CREDIT", OutgoingDirectionValue: "DEBIT");
        var result = await ParseAsync(csv, "AUD", mapping);
        var row = Assert.Single(result.Rows);
        Assert.Equal(0m, row.Amount);
        Assert.Equal(direction, row.Direction);
    }

    [Fact]
    public async Task RejectsAnAmountCurrencyThatConflictsWithTheAccount()
    {
        const string csv = "Date,Description,Amount\n2025-01-15,Market,USD 10.00";

        var exception = await Assert.ThrowsAsync<ImportValidationException>(
            () => ParseAsync(csv, "AUD", SignedAmountMapping("yyyy-MM-dd")));

        Assert.Equal("CurrencyMismatch", exception.Code);
        Assert.Equal(2, exception.RowNumber);
        Assert.DoesNotContain("USD", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RejectsUnmappedDirectionValuesWithoutEchoingThem()
    {
        const string csv = "Date,Description,Amount,Type\n2025-01-15,Meal,9.50,UNKNOWN";
        var mapping = new ImportMapping(
            0,
            1,
            "yyyy-MM-dd",
            ImportAmountMode.AmountWithDirection,
            AmountColumn: 2,
            DirectionColumn: 3,
            IncomingDirectionValue: "CREDIT",
            OutgoingDirectionValue: "DEBIT");

        var exception = await Assert.ThrowsAsync<ImportValidationException>(
            () => ParseAsync(csv, "AUD", mapping));

        Assert.Equal("InvalidDirection", exception.Code);
        Assert.Equal(2, exception.RowNumber);
        Assert.DoesNotContain("UNKNOWN", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AcceptsUnlabelledNumericMerchantReferences()
    {
        const string csv = "Date,Description,Amount\n2025-01-15,Merchant 4029357700 AUS,9.50";
        var result = await ParseAsync(csv, "AUD", SignedAmountMapping("yyyy-MM-dd"));
        Assert.Equal("Merchant 4029357700 AUS", Assert.Single(result.Rows).Description);
    }

    [Fact]
    public async Task RejectsSensitiveDescriptionsWithoutEchoingTheirContents()
    {
        const string csv = "Date,Description,Amount\n2025-01-15,Account 1234567890,9.50";

        var exception = await Assert.ThrowsAsync<ImportValidationException>(
            () => ParseAsync(csv, "AUD", SignedAmountMapping("yyyy-MM-dd")));

        Assert.Equal("InvalidDescription", exception.Code);
        Assert.Equal(2, exception.RowNumber);
        Assert.Equal("Description", exception.Field);
        Assert.Contains("financial identifiers", exception.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("1234567890", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task EnforcesRowAndByteLimits()
    {
        const string csv = "Date,Description,Amount\n2025-01-15,Market,1.00\n2025-01-16,Meal,2.00";
        var mapping = SignedAmountMapping("yyyy-MM-dd");
        var rowLimit = await Assert.ThrowsAsync<ImportValidationException>(
            () => ParseAsync(csv, "AUD", mapping, new ImportLimits(1024, 1, 5)));
        var byteLimit = await Assert.ThrowsAsync<ImportValidationException>(
            () => ParseAsync(csv, "AUD", mapping, new ImportLimits(20, 10, 5)));

        Assert.Equal("RowLimitExceeded", rowLimit.Code);
        Assert.Equal("FileSizeLimitExceeded", byteLimit.Code);
    }

    [Fact]
    public async Task ParsesBalanceKeepingSignAndTreatingBlankAsNull()
    {
        const string quoted = "Date,Description,Amount,Balance\n2025-01-15,A,10.00,\"1,234.50\"\n2025-01-16,B,5.00,-20.25\n2025-01-17,C,5.00,";
        var mapping = SignedAmountMapping("yyyy-MM-dd") with { BalanceColumn = 3 };

        var result = await ParseAsync(quoted, "AUD", mapping);

        Assert.Collection(
            result.Rows,
            row => Assert.Equal(1234.50m, row.Balance),
            row => Assert.Equal(-20.25m, row.Balance),
            row => Assert.Null(row.Balance));
    }

    [Fact]
    public async Task BalanceIsNullWhenNotMapped()
    {
        const string csv = "Date,Description,Amount,Balance\n2025-01-15,A,10.00,99.00";

        var result = await ParseAsync(csv, "AUD", SignedAmountMapping("yyyy-MM-dd"));

        Assert.Null(Assert.Single(result.Rows).Balance);
    }

    [Fact]
    public async Task RejectsInvalidBalanceWithBalanceFieldAndRowNumber()
    {
        const string csv = "Date,Description,Amount,Balance\n2025-01-15,A,10.00,abc";
        var mapping = SignedAmountMapping("yyyy-MM-dd") with { BalanceColumn = 3 };

        var exception = await Assert.ThrowsAsync<ImportValidationException>(
            () => ParseAsync(csv, "AUD", mapping));

        Assert.Equal("InvalidAmount", exception.Code);
        Assert.Equal(2, exception.RowNumber);
        Assert.Equal("Balance", exception.Field);
        Assert.Contains("balance", exception.Message, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("abc", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RejectsBalanceCurrencyMismatch()
    {
        const string csv = "Date,Description,Amount,Balance\n2025-01-15,A,10.00,USD 5.00";
        var mapping = SignedAmountMapping("yyyy-MM-dd") with { BalanceColumn = 3 };

        var exception = await Assert.ThrowsAsync<ImportValidationException>(
            () => ParseAsync(csv, "AUD", mapping));

        Assert.Equal("CurrencyMismatch", exception.Code);
        Assert.Equal("Balance", exception.Field);
        Assert.DoesNotContain("USD", exception.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("AUD")]
    [InlineData("9999999999999999.00")]
    public async Task RejectsBalanceThatIsOnlyACurrencyCodeOrExceedsStorageRange(string balance)
    {
        var csv = $"Date,Description,Amount,Balance\n2025-01-15,A,10.00,{balance}";
        var mapping = SignedAmountMapping("yyyy-MM-dd") with { BalanceColumn = 3 };

        var exception = await Assert.ThrowsAsync<ImportValidationException>(
            () => ParseAsync(csv, "AUD", mapping));

        Assert.Equal("InvalidAmount", exception.Code);
        Assert.Equal("Balance", exception.Field);
    }

    private Task<CsvImportResult> ParseAsync(
        string csv,
        string currencyCode,
        ImportMapping mapping,
        ImportLimits? limits = null) =>
        parser.ParseAsync(
            new MemoryStream(Encoding.UTF8.GetBytes(csv)),
            currencyCode,
            mapping,
            limits ?? new ImportLimits(1024 * 1024, 10_000, 5),
            2026,
            CancellationToken.None);

    private static ImportMapping SignedAmountMapping(
        string dateFormat = "dd/MM/yyyy") =>
        new(
            0,
            1,
            dateFormat,
            ImportAmountMode.Signed,
            SignedAmountColumn: 2,
            IncomingSign: IncomingSign.Positive);

    private static ImportMapping SeparateAmountMapping() =>
        new(
            0,
            1,
            "yyyy-MM-dd",
            ImportAmountMode.SeparateIncomingOutgoing,
            IncomingAmountColumn: 2,
            OutgoingAmountColumn: 3);
}
