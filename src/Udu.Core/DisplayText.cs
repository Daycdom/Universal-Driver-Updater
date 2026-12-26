using System.Globalization;

namespace Udu.Core;

/// <summary>Makes text that came from a device safe to show.</summary>
public static class DisplayText
{
    private const int MaxLength = 100;

    /// <summary>Removes control and hidden direction characters, and shortens very long text.</summary>
    public static string Clean(string? text)
    {
        var kept = new string([.. (text ?? "").Where(IsVisible)]).Trim();
        if (kept.Length <= MaxLength)
        {
            return kept;
        }

        // Do not cut a character that is stored as two halves.
        var end = char.IsHighSurrogate(kept[MaxLength - 2]) ? MaxLength - 2 : MaxLength - 1;
        return kept[..end] + "…";
    }

    private static bool IsVisible(char c) => char.GetUnicodeCategory(c) is not
        (UnicodeCategory.Control or UnicodeCategory.Format
        or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator);
}
