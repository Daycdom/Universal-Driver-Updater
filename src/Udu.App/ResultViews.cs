using Udu.Core;

namespace Udu.App;

/// <summary>A heading with the parts below it.</summary>
public sealed class GroupView(ResultGroup group, Downloads? downloads = null)
{
    public string Heading { get; } = $"{group.Heading} ({group.Parts.Count})";

    public string Explanation { get; } = group.Explanation;

    public IReadOnlyList<PartView> Parts { get; } = [.. group.Parts.Select(part => new PartView(part, downloads))];
}

/// <summary>One part with its result and links.</summary>
public sealed class PartView
{
    public PartView(CheckedPart part, Downloads? downloads = null)
    {
        ArgumentNullException.ThrowIfNull(part);

        Name = DisplayText.Clean(part.Part.Name);
        Type = part.Part.Type.Label();
        Text = ResultText.For(part.Result);

        // A direct download is for someone who needs it. For a current driver, the page is enough.
        var links = new List<LinkView>();
        var isNeeded = part.Result.Kind != ResultKind.UpToDate;
        if (isNeeded && downloads is not null && part.Result.Installer is { } installer)
        {
            Download = new DownloadView(installer, downloads, Name);
        }
        else if (isNeeded && part.Result.Download is { } download)
        {
            links.Add(new LinkView("Download", download, Name));
        }

        if (part.Result.Page is { } page)
        {
            links.Add(new LinkView("Open", page, Name));
        }

        // One button for the best place, and a menu for the rest.
        var more = part.OtherPages.Select(other => new LinkView("Open", other.Page, Name)).ToList();
        if (part.Search is { } search)
        {
            var find = new LinkView("Find", search.Link, Name, search.Site);
            if (part.IsGeneralPage)
            {
                more.InsertRange(0, links);
                links = [find];
            }
            else
            {
                more.Insert(0, find);
            }
        }

        Links = links;
        MoreLinks = more;
    }

    public string Name { get; }

    public string Type { get; }

    public string Text { get; }

    /// <summary>Set when this program can download the driver itself.</summary>
    public DownloadView? Download { get; }

    public IReadOnlyList<LinkView> Links { get; }

    /// <summary>Other places to look, in case the first one does not have the driver.</summary>
    public IReadOnlyList<LinkView> MoreLinks { get; }

    public bool HasMoreLinks => MoreLinks.Count > 0;

    public string MoreLinksName => $"More links for {Name}";
}

/// <summary>A button that opens a manufacturer's site. It always shows which one.</summary>
public sealed class LinkView(string action, HttpsLink link, string part, string? site = null)
{
    public HttpsLink Link { get; } = link;

    /// <summary>What the button shows. IdnHost shows look-alike letters for what they are.</summary>
    public string Text { get; } = action switch
    {
        "Download" => $"Download now from {link.Uri.IdnHost}",
        "Find" => $"Find its page on {site} (through {link.Uri.IdnHost})",
        _ => $"{action} {link.Uri.IdnHost}",
    };

    /// <summary>What a screen reader says, because the button alone does not tell which part it is for.</summary>
    public string FullText => $"{Text} for {part}";

    public string Address { get; } = link.Uri.AbsoluteUri;
}
