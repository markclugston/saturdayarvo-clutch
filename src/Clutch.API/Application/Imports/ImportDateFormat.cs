namespace Clutch.API.Application.Imports;

/// <summary>
/// The date formats an import accepts and how a value is read in one. The browser copy is
/// importDateFormats.ts; both are tested on importDateSamples.json.
/// </summary>
public static class ImportDateFormat
{
    private static readonly string[] Months =
    [
        "January", "February", "March", "April", "May", "June",
        "July", "August", "September", "October", "November", "December",
    ];

    /// <summary>Every order, separator, month style and year length. The first that fits is the default.</summary>
    public static IReadOnlyList<string> All { get; } = Build();

    // Saved by earlier versions: still read, never detected or offered.
    private static readonly HashSet<string> Supported = new(
        [.. All, "d/M/yyyy", "M/d/yyyy"],
        StringComparer.Ordinal);

    public static bool IsSupported(string? format) => format is not null && Supported.Contains(format);

    /// <summary>A two-digit year is the latest one not after <paramref name="currentYear"/>.</summary>
    public static bool TryParse(string value, string format, int currentYear, out DateOnly date)
    {
        date = default;
        if (!IsSupported(format))
        {
            return false;
        }

        // Without separators, unpadded days and months would be ambiguous.
        var separated = format.AsSpan().IndexOfAny(['-', '/', '.', ' ']) >= 0;
        int year = 0, month = 0, day = 0, position = 0;
        for (var index = 0; index < format.Length;)
        {
            var token = format[index];
            var length = 1;
            while (index + length < format.Length && format[index + length] == token)
            {
                length++;
            }

            index += length;
            switch (token)
            {
                case 'y':
                    if (!ReadNumber(value, ref position, length, length, out year))
                    {
                        return false;
                    }

                    if (length == 2)
                    {
                        year += currentYear - (currentYear % 100);
                        year -= year > currentYear ? 100 : 0;
                    }

                    break;
                case 'M' when length > 2:
                    if (!ReadMonthName(value, ref position, length == 3, out month))
                    {
                        return false;
                    }

                    break;
                case 'M':
                    if (!ReadNumber(value, ref position, separated ? 1 : 2, 2, out month))
                    {
                        return false;
                    }

                    break;
                case 'd':
                    if (!ReadNumber(value, ref position, separated ? 1 : 2, 2, out day))
                    {
                        return false;
                    }

                    break;
                default:
                    if (position >= value.Length || value[position] != token)
                    {
                        return false;
                    }

                    position++;
                    break;
            }
        }

        if (position != value.Length
            || year < 1
            || month is < 1 or > 12
            || day < 1
            || day > DateTime.DaysInMonth(year, month))
        {
            return false;
        }

        date = new DateOnly(year, month, day);
        return true;
    }

    private static bool ReadNumber(string value, ref int position, int minimum, int maximum, out int number)
    {
        number = 0;
        var digits = 0;
        while (digits < maximum && position < value.Length && char.IsAsciiDigit(value[position]))
        {
            number = (number * 10) + (value[position] - '0');
            position++;
            digits++;
        }

        return digits >= minimum;
    }

    private static bool ReadMonthName(string value, ref int position, bool shortName, out int month)
    {
        var rest = value.AsSpan(position);
        for (var index = 0; index < Months.Length; index++)
        {
            var name = shortName ? Months[index].AsSpan(0, 3) : Months[index].AsSpan();
            if (rest.StartsWith(name, StringComparison.OrdinalIgnoreCase))
            {
                position += name.Length;
                month = index + 1;
                return true;
            }
        }

        month = 0;
        return false;
    }

    private static string[] Build()
    {
        // Y, M and D stand for the year, month and day tokens.
        string[] orders =
        [
            "Y-M-D", "D/M/Y", "M/D/Y", "D-M-Y", "M-D-Y", "D.M.Y", "M.D.Y", "Y/M/D", "Y.M.D",
            "Y M D", "D M Y", "M D Y", "YMD", "DMY", "MDY",
        ];
        return
        [
            .. from order in orders
               from month in new[] { "MM", "MMM", "MMMM" }
               from year in new[] { "yyyy", "yy" }
               select string.Concat(order.Select(part => part switch
               {
                   'Y' => year,
                   'M' => month,
                   'D' => "dd",
                   _ => part.ToString(),
               })),
        ];
    }
}
