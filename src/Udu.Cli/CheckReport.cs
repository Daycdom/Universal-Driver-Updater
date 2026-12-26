using Udu.Core;

namespace Udu.Cli;

/// <summary>Prints the result for each part, with what needs attention first.</summary>
internal static class CheckReport
{
    public static void Write(TextWriter output, IReadOnlyList<CheckedPart> parts, bool all)
    {
        var groups = ResultGroup.From(parts);
        foreach (var group in groups.Where(group => all || group.Attention != Attention.Fine))
        {
            output.WriteLine();
            output.WriteLine(group.Heading);
            foreach (var part in group.Parts)
            {
                WritePart(output, part);
            }
        }

        output.WriteLine();
        output.WriteLine($"{parts.Count} parts checked.");
        if (!all && groups.FirstOrDefault(group => group.Attention == Attention.Fine) is { } fine)
        {
            output.WriteLine($"{fine.Parts.Count} need nothing. Add --all to see them.");
        }
    }

    private static void WritePart(TextWriter output, CheckedPart part)
    {
        output.WriteLine();
        output.WriteLine($"  {DisplayText.Clean(part.Part.Name)} ({part.Part.Type.Label()})");
        output.WriteLine($"    {ResultText.For(part.Result)}");
        if (part.Result.Download is { } download)
        {
            output.WriteLine($"    Download: {download}");
        }

        if (part.Result.Page is { } page)
        {
            output.WriteLine($"    {page}");
        }

        if (part.Search is { } search)
        {
            output.WriteLine($"    Find its page on {search.Site} (through DuckDuckGo): {search.Link}");
        }

        foreach (var other in part.OtherPages)
        {
            output.WriteLine($"    Also from {DisplayText.Clean(other.Manufacturer)}: {other.Page}");
        }
    }
}
