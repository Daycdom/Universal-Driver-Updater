namespace Udu.Core;

/// <summary>What a user needs to do about a part, most urgent first.</summary>
public enum Attention
{
    NoDriver = 0,
    NotWorking,
    UpdateAvailable,
    LookOnPage,
    NotChecked,
    NothingNewer,
    Fine,
}

/// <summary>The parts that need the same thing from the user.</summary>
public sealed record ResultGroup(Attention Attention, string Heading, string Explanation, IReadOnlyList<CheckedPart> Parts)
{
    /// <summary>Puts each part in exactly one group. Empty groups are left out.</summary>
    public static IReadOnlyList<ResultGroup> From(IEnumerable<CheckedPart> parts)
    {
        ArgumentNullException.ThrowIfNull(parts);

        return
        [
            .. parts.GroupBy(AttentionFor)
                .OrderBy(group => group.Key)
                .Select(group => new ResultGroup(
                    group.Key,
                    Texts(group.Key).Heading,
                    Texts(group.Key).Explanation,
                    [.. group.OrderBy(part => part.Part.Type == PartType.Other).ThenBy(part => part.Part.Type)])),
        ];
    }

    public static Attention AttentionFor(CheckedPart part)
    {
        ArgumentNullException.ThrowIfNull(part);

        if (part.Part.IsMissingDriver)
        {
            return Attention.NoDriver;
        }

        return part.Part.HasProblem ? Attention.NotWorking : part.Result.Kind switch
        {
            ResultKind.UpdateAvailable => Attention.UpdateAvailable,
            ResultKind.ManufacturerPage => Attention.LookOnPage,
            ResultKind.FinalVersion or ResultKind.NoneAvailable => Attention.NothingNewer,
            ResultKind.UpToDate or ResultKind.ProvidedByWindows => Attention.Fine,
            _ => Attention.NotChecked,
        };
    }

    private static (string Heading, string Explanation) Texts(Attention attention) => attention switch
    {
        Attention.NoDriver => ("No driver installed", "Windows has no driver for these parts, so they may not work."),
        Attention.NotWorking => ("Not working", "Windows reports a problem with these parts."),
        Attention.UpdateAvailable => ("Update available", "The manufacturer lists a newer driver than yours."),
        Attention.LookOnPage => ("Look on the manufacturer's page", "This program cannot tell whether a newer driver exists. The manufacturer's page can, and the download starts there."),
        Attention.NotChecked => ("Could not check", "This does not mean that there is no driver."),
        Attention.NothingNewer => ("No newer driver offered", "The manufacturer no longer updates these parts, or offers no driver for your version of Windows."),
        _ => ("Nothing to do", "These drivers are up to date or built into Windows."),
    };
}
