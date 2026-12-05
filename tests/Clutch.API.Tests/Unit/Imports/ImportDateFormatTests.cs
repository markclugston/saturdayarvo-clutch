using System.Globalization;
using Clutch.API.Application.Imports;

namespace Clutch.API.Tests.Unit.Imports;

public sealed class ImportDateFormatTests
{
    private const int CurrentYear = 2026;

    [Fact]
    public void Every_order_month_style_and_year_length_is_supported_in_order()
    {
        Assert.Equal(90, ImportDateFormat.All.Count);
        Assert.Equal(90, ImportDateFormat.All.Distinct().Count());
        Assert.Equal(
            ["yyyy-MM-dd", "yy-MM-dd", "yyyy-MMM-dd", "yy-MMM-dd", "yyyy-MMMM-dd", "yy-MMMM-dd", "dd/MM/yyyy"],
            ImportDateFormat.All.Take(7));
        Assert.Equal("MMMMddyy", ImportDateFormat.All[^1]);
    }

    [Theory]
    [InlineData("dd-MMM-yy", true)]
    [InlineData("d/M/yyyy", true)]
    [InlineData("M/d/yyyy", true)]
    [InlineData("d/M/yy", false)]
    [InlineData("yyyy/MM-dd", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void Only_listed_and_legacy_formats_are_supported(string? format, bool supported) =>
        Assert.Equal(supported, ImportDateFormat.IsSupported(format));

    [Theory]
    [InlineData("14-Aug-26", "dd-MMM-yy", "2026-08-14")]
    [InlineData("14-August-2026", "dd-MMMM-yyyy", "2026-08-14")]
    [InlineData("5/3/2024", "d/M/yyyy", "2024-03-05")]
    [InlineData("5/3/2024", "M/d/yyyy", "2024-05-03")]
    [InlineData("01/01/27", "dd/MM/yy", "1927-01-01")]
    public void A_matching_value_is_read(string value, string format, string expected)
    {
        Assert.True(ImportDateFormat.TryParse(value, format, CurrentYear, out var date));
        Assert.Equal(DateOnly.Parse(expected, CultureInfo.InvariantCulture), date);
    }

    [Theory]
    [InlineData("30-Feb-2026", "dd-MMM-yyyy")]
    [InlineData("14-Agu-26", "dd-MMM-yy")]
    [InlineData("2026814", "yyyyMMdd")]
    [InlineData("14/08/2026", "unknown")]
    public void A_value_that_does_not_fit_is_refused(string value, string format) =>
        Assert.False(ImportDateFormat.TryParse(value, format, CurrentYear, out _));
}
