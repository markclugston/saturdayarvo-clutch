using System.Globalization;
using System.Text;
using Clutch.API.Application.Imports;
using Clutch.API.Domain.Accounts;
using Clutch.API.Domain.Imports;
using Clutch.API.Domain.Shared;
using Clutch.API.Domain.Transactions;
using CsvHelper;
using CsvHelper.Configuration;

namespace Clutch.API.Infrastructure.Imports;

public sealed class CsvImportParser
{
    private const int MaximumCellLength = 4096;
    private const int MaximumColumnCount = 100;
    private const int MaximumColumnNameLength = 200;

    public async Task<CsvImportResult> ParseAsync(
        Stream source,
        string currencyCode,
        ImportMapping mapping,
        ImportLimits limits,
        int currentYear,
        CancellationToken cancellationToken)
    {
        if (!Currency.TryGet(currencyCode, out var currency) || currency is null)
        {
            throw new ImportValidationException(
                "InvalidCurrency",
                "The account currency is not supported.");
        }

        if (source.CanSeek && source.Length - source.Position > limits.MaxFileSizeBytes)
        {
            throw new ImportValidationException(
                "FileSizeLimitExceeded",
                "The file exceeds the configured size limit.");
        }

        var formats = CurrencyAmountFormatRegistry.GetFormats(currencyCode);
        if (formats.Count == 0)
        {
            throw new ImportValidationException(
                "InvalidCurrency",
                "The account currency is not supported.");
        }

        // Narrowed by each amount and balance read, so the file decides its own number format.
        var candidates = formats.ToList();
        var configuration = new CsvConfiguration(CultureInfo.InvariantCulture)
        {
            Delimiter = ",",
            HasHeaderRecord = true,
            Mode = CsvMode.RFC4180,
            TrimOptions = TrimOptions.Trim,
            ExceptionMessagesContainRawData = false,
        };

        try
        {
            using var boundedStream = new BoundedReadStream(source, limits.MaxFileSizeBytes);
            using var reader = new StreamReader(
                boundedStream,
                new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true),
                detectEncodingFromByteOrderMarks: true,
                leaveOpen: true);
            using var csv = new CsvReader(reader, configuration);

            if (!await csv.ReadAsync().ConfigureAwait(false) || !csv.ReadHeader())
            {
                throw new ImportValidationException(
                    "EmptyFile",
                    "The file does not contain a header row.");
            }

            var header = csv.HeaderRecord;
            if (header is null || header.Length == 0)
            {
                throw new ImportValidationException(
                    "EmptyFile",
                    "The file does not contain a header row.");
            }

            if (header.Length > MaximumColumnCount
                || header.Any(name => name.Trim().Length is 0 or > MaximumColumnNameLength))
            {
                throw new ImportValidationException(
                    "InvalidHeader",
                    "The header row must name every column, with up to 100 columns of 200 characters or fewer.");
            }

            ImportMappingValidator.Validate(mapping, header.Length);
            var rows = new List<ParsedImportRow>();
            var rowNumber = 1;
            while (await csv.ReadAsync().ConfigureAwait(false))
            {
                cancellationToken.ThrowIfCancellationRequested();
                rowNumber++;

                if (rows.Count >= limits.MaxRowsPerImport)
                {
                    throw new ImportValidationException(
                        "RowLimitExceeded",
                        "The file exceeds the configured row limit.",
                        rowNumber);
                }

                var columns = csv.Parser.Record;
                if (columns is null || columns.Length < header.Length)
                {
                    throw InvalidRow(rowNumber, "Columns");
                }

                var dateValue = ReadField(csv, mapping.DateColumn, rowNumber, "TransactionDate");
                var description = ReadField(csv, mapping.DescriptionColumn, rowNumber, "Description");
                if (description.Length > AccountDescriptionValidator.MaximumLength
                    || description.Length > MaximumCellLength
                    || !AccountDescriptionValidator.IsValid(description))
                {
                    throw new ImportValidationException(
                        "InvalidDescription",
                        "A transaction description must be non-empty, at most 200 characters, and must not contain financial identifiers.",
                        rowNumber,
                        "Description");
                }

                if (!ImportDateFormat.TryParse(
                    dateValue,
                    mapping.DateFormat,
                    currentYear,
                    out var transactionDate))
                {
                    throw new ImportValidationException(
                        "InvalidDate",
                        "A transaction date does not match the selected date format.",
                        rowNumber,
                        "TransactionDate");
                }

                var (amount, direction) = ParseAmount(csv, mapping, candidates, currency!, rowNumber);
                decimal? balance = null;
                if (mapping.BalanceColumn is not null)
                {
                    var balanceValue = ReadField(csv, mapping.BalanceColumn.Value, rowNumber, "Balance");
                    if (balanceValue.Length > 0)
                    {
                        balance = ParseDecimal(balanceValue, candidates, currency!, rowNumber, "Balance");
                    }
                }

                rows.Add(new ParsedImportRow(
                    rowNumber,
                    transactionDate,
                    description,
                    amount,
                    direction,
                    balance));
            }

            if (rows.Count == 0)
            {
                throw new ImportValidationException(
                    "EmptyFile",
                    "The file does not contain any transaction rows.");
            }

            return new CsvImportResult(rows, candidates[0]);
        }
        catch (ImportValidationException)
        {
            throw;
        }
        catch (CsvHelperException)
        {
            throw new ImportValidationException(
                "MalformedCsv",
                "The file is malformed or does not match the selected delimiter.");
        }
        catch (DecoderFallbackException)
        {
            throw new ImportValidationException(
                "MalformedCsv",
                "The file must use a supported text encoding.");
        }
        catch (IOException exception) when (exception is FileSizeLimitIOException)
        {
            throw new ImportValidationException(
                "FileSizeLimitExceeded",
                "The file exceeds the configured size limit.");
        }
    }

    private static (decimal Amount, TransactionDirection Direction) ParseAmount(
        CsvReader csv,
        ImportMapping mapping,
        List<CurrencyAmountFormat> candidates,
        Currency currency,
        int rowNumber)
    {
        switch (mapping.AmountMode)
        {
            case ImportAmountMode.Signed:
            {
                var value = ParseDecimal(
                    ReadField(csv, mapping.SignedAmountColumn!.Value, rowNumber, "Amount"),
                    candidates,
                    currency,
                    rowNumber);
                if (value == 0)
                {
                    return (0, TransactionDirection.Outgoing);
                }

                var incoming = mapping.IncomingSign == IncomingSign.Positive
                    ? value > 0
                    : value < 0;
                return (decimal.Abs(value), incoming
                    ? TransactionDirection.Incoming
                    : TransactionDirection.Outgoing);
            }
            case ImportAmountMode.SeparateIncomingOutgoing:
            {
                var incomingValue = ReadField(
                    csv,
                    mapping.IncomingAmountColumn!.Value,
                    rowNumber,
                    "IncomingAmount");
                var outgoingValue = ReadField(
                    csv,
                    mapping.OutgoingAmountColumn!.Value,
                    rowNumber,
                    "OutgoingAmount");
                var incomingAmount = ParseOptionalMagnitude(
                    incomingValue,
                    candidates,
                    currency,
                    rowNumber);
                var outgoingAmount = ParseOptionalMagnitude(
                    outgoingValue,
                    candidates,
                    currency,
                    rowNumber);

                if (incomingAmount is null && outgoingAmount is null)
                {
                    // Balance-only line such as an opening balance: keep it as a zero amount.
                    return (0, TransactionDirection.Outgoing);
                }

                if (incomingAmount is > 0 && outgoingAmount is > 0)
                {
                    throw InvalidAmount(rowNumber);
                }

                if (incomingAmount is > 0)
                {
                    return (incomingAmount.Value, TransactionDirection.Incoming);
                }

                if (outgoingAmount is > 0)
                {
                    return (outgoingAmount.Value, TransactionDirection.Outgoing);
                }

                return incomingAmount is not null && outgoingAmount is null
                    ? (0, TransactionDirection.Incoming)
                    : (0, TransactionDirection.Outgoing);
            }
            case ImportAmountMode.AmountWithDirection:
            {
                var amount = ParseDecimal(
                    ReadField(csv, mapping.AmountColumn!.Value, rowNumber, "Amount"),
                    candidates,
                    currency,
                    rowNumber);
                var directionValue = ReadField(
                    csv,
                    mapping.DirectionColumn!.Value,
                    rowNumber,
                    "Direction");
                if (amount < 0)
                {
                    throw InvalidAmount(rowNumber);
                }

                var direction = directionValue == mapping.IncomingDirectionValue
                    ? TransactionDirection.Incoming
                    : directionValue == mapping.OutgoingDirectionValue
                        ? TransactionDirection.Outgoing
                        : (TransactionDirection?)null;
                if (direction is null)
                {
                    throw new ImportValidationException(
                        "InvalidDirection",
                        "A transaction direction does not match the selected mapping.",
                        rowNumber,
                        "Direction");
                }

                return (amount, direction.Value);
            }
            default:
                throw new ImportValidationException(
                    "InvalidMapping",
                    "The amount mapping is invalid.",
                    field: "AmountMode");
        }
    }

    private static decimal? ParseOptionalMagnitude(
        string value,
        List<CurrencyAmountFormat> candidates,
        Currency currency,
        int rowNumber)
    {
        if (value.Length == 0)
        {
            return null;
        }

        return decimal.Abs(ParseDecimal(value, candidates, currency, rowNumber));
    }

    // Drops the formats that cannot read the value. With at most two minor units, every format
    // that reads a value reads it alike, so values read earlier never change.
    private static decimal ParseDecimal(
        string value,
        List<CurrencyAmountFormat> candidates,
        Currency currency,
        int rowNumber,
        string field = "Amount")
    {
        if (value.Length == 0 || value.Length > MaximumCellLength)
        {
            throw InvalidAmount(rowNumber, field);
        }

        value = RemoveCurrencyCode(value, currency, rowNumber, field);
        if (value.Length == 0)
        {
            throw InvalidAmount(rowNumber, field);
        }

        decimal? result = null;
        for (var index = 0; index < candidates.Count;)
        {
            if (TryReadDecimal(value, candidates[index], currency, out var read))
            {
                result ??= read;
                index++;
            }
            else
            {
                candidates.RemoveAt(index);
            }
        }

        // An empty set fails the whole file here, so it is never used again.
        return result ?? throw InvalidAmount(rowNumber, field);
    }

    private static bool TryReadDecimal(
        string value,
        CurrencyAmountFormat format,
        Currency currency,
        out decimal result)
    {
        result = 0;
        var isNegative = value[0] == '-';
        var hasSign = isNegative || value[0] == '+';
        var unsignedValue = hasSign ? value[1..] : value;
        var pieces = unsignedValue.Split(format.DecimalSeparator, StringSplitOptions.None);
        if (pieces.Length > 2
            || pieces[0].Length == 0
            || (pieces.Length == 2 && pieces[1].Length == 0))
        {
            return false;
        }

        if (pieces.Length == 2
            && (pieces[1].Length > currency.MinorUnits
                || !pieces[1].All(character => character is >= '0' and <= '9')))
        {
            return false;
        }

        var integerGroups = pieces[0].Split(format.GroupSeparator, StringSplitOptions.None);
        if (integerGroups.Any(group => group.Length == 0
                || !group.All(character => character is >= '0' and <= '9'))
            || integerGroups.Length > 1
                && (integerGroups[0].Length > 3
                    || integerGroups.Skip(1).Any(group => group.Length != 3)))
        {
            return false;
        }

        var normalized = string.Concat(integerGroups);
        if (pieces.Length == 2)
        {
            normalized += $".{pieces[1]}";
        }

        // Stay within the decimal(19,4) storage range so persistence cannot fail later.
        if (!decimal.TryParse(
            normalized,
            NumberStyles.AllowDecimalPoint,
            CultureInfo.InvariantCulture,
            out var amount)
            || amount >= 1_000_000_000_000_000m)
        {
            return false;
        }

        result = isNegative ? -amount : amount;
        return true;
    }

    private static string RemoveCurrencyCode(
        string value,
        Currency currency,
        int rowNumber,
        string field = "Amount")
    {
        var tokens = value.Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries);
        var codes = tokens.Where(token => Currency.TryGet(token, out _)).ToArray();
        if (codes.Length == 0)
        {
            return value;
        }

        if (codes.Length != 1
            || !string.Equals(codes[0], currency.Code, StringComparison.Ordinal))
        {
            throw new ImportValidationException(
                "CurrencyMismatch",
                $"A mapped {FieldLabel(field)} uses a currency that conflicts with the selected account.",
                rowNumber,
                field);
        }

        return string.Join(' ', tokens.Where(token => !string.Equals(
            token,
            currency.Code,
            StringComparison.Ordinal)));
    }

    private static string ReadField(
        CsvReader csv,
        int column,
        int rowNumber,
        string field)
    {
        var value = csv.GetField(column);
        if (value is null || value.Length > MaximumCellLength)
        {
            throw InvalidRow(rowNumber, field);
        }

        return value;
    }

    private static ImportValidationException InvalidRow(int rowNumber, string field) =>
        new("InvalidRow", "A mapped value is missing or invalid.", rowNumber, field);

    private static ImportValidationException InvalidAmount(int rowNumber, string field = "Amount") =>
        new("InvalidAmount", $"A transaction {FieldLabel(field)} is invalid.", rowNumber, field);

    private static string FieldLabel(string field) =>
        field == "Balance" ? "balance" : "amount";

    private sealed class BoundedReadStream(Stream inner, int maximumBytes) : Stream
    {
        private int bytesRead;

        public override bool CanRead => inner.CanRead;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            var read = ReadBounded(buffer.AsSpan(offset, count));
            return read;
        }

        public override int Read(Span<byte> buffer) => ReadBounded(buffer);

        public override async ValueTask<int> ReadAsync(
            Memory<byte> buffer,
            CancellationToken cancellationToken = default)
        {
            if (bytesRead >= maximumBytes)
            {
                var probe = new byte[1];
                var probeRead = await inner.ReadAsync(probe, cancellationToken).ConfigureAwait(false);
                if (probeRead > 0)
                {
                    throw new FileSizeLimitIOException();
                }

                return 0;
            }

            var allowed = Math.Min(buffer.Length, maximumBytes - bytesRead);
            var read = await inner.ReadAsync(buffer[..allowed], cancellationToken).ConfigureAwait(false);
            bytesRead += read;
            return read;
        }

        public override Task<int> ReadAsync(
            byte[] buffer,
            int offset,
            int count,
            CancellationToken cancellationToken) =>
            ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

        public override void Flush() => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) =>
            throw new NotSupportedException();

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                inner.Dispose();
            }

            base.Dispose(disposing);
        }

        private int ReadBounded(Span<byte> buffer)
        {
            if (bytesRead >= maximumBytes)
            {
                Span<byte> probe = stackalloc byte[1];
                if (inner.Read(probe) > 0)
                {
                    throw new FileSizeLimitIOException();
                }

                return 0;
            }

            var allowed = Math.Min(buffer.Length, maximumBytes - bytesRead);
            var read = inner.Read(buffer[..allowed]);
            bytesRead += read;
            return read;
        }
    }

    private sealed class FileSizeLimitIOException : IOException
    {
    }
}
