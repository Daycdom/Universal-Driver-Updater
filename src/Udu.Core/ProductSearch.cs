using System.Text.RegularExpressions;

namespace Udu.Core;

/// <summary>
/// A web search that opens the page of one product on its manufacturer's own site. Used when the address of that page
/// cannot be worked out, because many sites use internal numbers in it.
/// </summary>
/// <remarks>
/// This program does not search. The user's browser does, and only when the user opens the link. In DuckDuckGo, a
/// backslash means "go to the first result" and "site:" leaves out all other sites. If going to the first result ever
/// stops working, the user sees the list of results on the manufacturer's site instead.
/// </remarks>
public sealed partial record ProductSearch
{
    private ProductSearch(HttpsLink link, string site) => (Link, Site) = (link, site);

    public HttpsLink Link { get; }

    /// <summary>The manufacturer's site that the results are limited to, such as hp.com.</summary>
    public string Site { get; }

    public static ProductSearch? For(Manufacturer maker, string? product)
    {
        ArgumentNullException.ThrowIfNull(maker);

        // A device chooses its own name, so it must not be able to add a search command such as another "site:".
        var words = NotInName().Replace(Marks().Replace(product ?? "", " "), " ").Trim();
        if (product == SourceAnswer.ModelOnLabel || words.Length is < 2 or > 80)
        {
            return null;
        }

        var site = maker.Domains[0];
        var query = $@"\{words} driver download support site:{site}";
        return HttpsLink.TryCreate($"https://duckduckgo.com/?q={Uri.EscapeDataString(query)}", out var link)
            ? new ProductSearch(link, site)
            : null;
    }

    [GeneratedRegex(@"\((?:R|TM|C)\)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Marks();

    // A minus sign in front of a word would leave that word out.
    [GeneratedRegex(@"(?:[^\p{L}\p{N}+.-]|(?<![\p{L}\p{N}])-)+", RegexOptions.CultureInvariant)]
    private static partial Regex NotInName();
}
