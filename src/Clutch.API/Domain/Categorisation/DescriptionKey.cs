using Clutch.API.Domain.Shared;

namespace Clutch.API.Domain.Categorisation;

/// <summary>
/// Two descriptions match exactly when their keys are equal: letter case and leading, trailing and
/// repeated spaces are ignored; every other character counts (FR-010).
/// </summary>
public static class DescriptionKey
{
    public static string For(string description) =>
        string.Join(' ', NameKey.For(description).Split(' ', StringSplitOptions.RemoveEmptyEntries));
}
