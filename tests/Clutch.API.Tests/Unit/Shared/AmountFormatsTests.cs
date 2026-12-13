using Clutch.API.Domain.Shared;

namespace Clutch.API.Tests.Unit.Shared;

public sealed class AmountFormatsTests
{
    [Fact]
    public void Both_separator_formats_are_offered() =>
        Assert.Equal(
            [
                ("dot-decimal-comma-grouping", ".", ","),
                ("comma-decimal-dot-grouping", ",", "."),
            ],
            AmountFormats.All.Select(format => (format.Id, format.DecimalSeparator, format.GroupSeparator)));
}
