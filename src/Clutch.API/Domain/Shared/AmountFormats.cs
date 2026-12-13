namespace Clutch.API.Domain.Shared;

public sealed record AmountFormat(
    string Id,
    string DecimalSeparator,
    string GroupSeparator,
    string Reference,
    string Version);

// The number formats an import file may use; the file itself decides which (072 FR-008).
public static class AmountFormats
{
    private const string RegistryReference = "CLDR";
    private const string RegistryVersion = "44.0";

    public static IReadOnlyList<AmountFormat> All { get; } =
    [
        new("dot-decimal-comma-grouping", ".", ",", RegistryReference, RegistryVersion),
        new("comma-decimal-dot-grouping", ",", ".", RegistryReference, RegistryVersion),
    ];
}
