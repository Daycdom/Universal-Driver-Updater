using Udu.Core;

namespace Udu.Cli;

/// <summary>Prints the result for each part, with what needs attention first.</summary>
internal static class CheckReport
{
    public static void Write(TextWriter output, IReadOnlyList<CheckedPart> parts, bool all)
    {
        Section("No driver installed", parts.Where(part => part.Part.IsMissingDriver));

        var problems = parts.Where(part => part.Part.HasProblem && !part.Part.IsMissingDriver).ToList();
        Section("Not working", problems);

        var working = parts.Where(part => !part.Part.IsMissingDriver).Except(problems).ToList();
        Section("Built-in parts", working.Where(part => IsShown(part) && part.Part.Product is null));
        Section("Plug-in devices", working.Where(part => IsShown(part) && part.Part.Product is not null));

        var windows = working.Where(IsFromWindows).ToList();
        if (all)
        {
            Section("Provided by Windows", windows);
        }

        output.WriteLine();
        output.WriteLine($"{parts.Count} parts checked.");
        if (!all && windows.Count > 0)
        {
            output.WriteLine($"{windows.Count} use a driver built into Windows and need nothing. Add --all to see them.");
        }

        void Section(string heading, IEnumerable<CheckedPart> section)
        {
            var list = section.OrderBy(part => part.Part.Type == PartType.Other).ThenBy(part => part.Part.Type).ToList();
            if (list.Count == 0)
            {
                return;
            }

            output.WriteLine();
            output.WriteLine(heading);
            foreach (var part in list)
            {
                WritePart(output, part);
            }
        }

        bool IsShown(CheckedPart part) => !IsFromWindows(part);
    }

    private static bool IsFromWindows(CheckedPart part) => part.Result.Kind == ResultKind.ProvidedByWindows;

    private static void WritePart(TextWriter output, CheckedPart part)
    {
        output.WriteLine();
        output.WriteLine($"  {DisplayText.Clean(part.Part.Name)} ({ScanReport.Label(part.Part.Type)})");
        output.WriteLine($"    {ResultText.For(part.Result)}");
        if (part.Result.Download is { } download)
        {
            output.WriteLine($"    Download: {download}");
        }

        if (part.Result.Page is { } page)
        {
            output.WriteLine($"    {page}");
        }

        foreach (var other in part.OtherPages)
        {
            output.WriteLine($"    Also from {DisplayText.Clean(other.Manufacturer)}: {other.Page}");
        }
    }
}
