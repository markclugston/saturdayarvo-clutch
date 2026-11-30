namespace Clutch.API.Domain.Shared;

/// <summary>
/// The rule for names that must be unique: two clash exactly when they differ only by letter case.
/// Services compare by this key, and storage holds it under a unique index.
/// </summary>
public static class NameKey
{
    /// <summary>
    /// Each character raised to upper case. The long s (U+017F) is not raised to S, as it is a
    /// different letter to the browser.
    /// </summary>
    public static string For(string name) =>
        string.Join('ſ', name.Split('ſ').Select(part => part.ToUpperInvariant()));
}
