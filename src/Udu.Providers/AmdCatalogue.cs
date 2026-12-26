using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using Udu.Core;

namespace Udu.Providers;

/// <summary>One entry in AMD's product list.</summary>
/// <param name="Title">AMD's name for it.</param>
/// <param name="Page">Its page.</param>
/// <param name="IsSeries">True for a group of products, whose page lists the products and no drivers.</param>
internal sealed record AmdProduct(string Title, HttpsLink Page, bool IsSeries);

/// <summary>AMD's own list of products, which its driver page contains.</summary>
internal sealed partial class AmdCatalogue
{
    private const string MobileChipset = "AMD Ryzen and Athlon Mobile (Chipset)";
    private readonly Dictionary<string, AmdProduct> _graphics = [];
    private readonly Dictionary<string, AmdProduct> _processors = [];
    private readonly Dictionary<string, AmdProduct> _chipsets = [];

    private AmdCatalogue()
    {
    }

    /// <summary>A graphics card that AMD certainly still supports.</summary>
    public AmdProduct? CurrentGraphics => _graphics.Values.LastOrDefault(
        product => !product.IsSeries && product.Page.Uri.AbsolutePath.Contains("/radeon-rx/", StringComparison.Ordinal));

    /// <exception cref="InvalidDataException">The page holds no product list that this can read.</exception>
    public static AmdCatalogue Parse(string page)
    {
        var match = ProductList().Match(page);
        if (!match.Success)
        {
            throw new InvalidDataException("AMD's driver page has no product list.");
        }

        using var list = JsonDocument.Parse(WebUtility.HtmlDecode(match.Groups[1].Value));
        var catalogue = new AmdCatalogue();
        if (list.RootElement.ValueKind == JsonValueKind.Object
            && list.RootElement.TryGetProperty("productTypes", out var types) && types.ValueKind == JsonValueKind.Array)
        {
            foreach (var type in types.EnumerateArray())
            {
                catalogue.Add(type);
            }
        }

        return catalogue._graphics.Count > 0 && catalogue._chipsets.Count > 0
            ? catalogue
            : throw new InvalidDataException("AMD's product list is empty.");
    }

    /// <summary>Finds a graphics card, or the processor when the graphics are part of it.</summary>
    public AmdProduct? FindGraphics(string name, string? processor)
    {
        var key = Key(name);
        if (_graphics.TryGetValue(key, out var card))
        {
            return card;
        }

        // Old drivers name a whole range, such as "Radeon HD 5800 Series". AMD lists that under "HD 5000".
        if (HdRange().Match(key) is { Success: true } range
            && _graphics.TryGetValue($"{range.Groups[1].Value}{range.Groups[2].Value}000{range.Groups[3].Value}", out var series))
        {
            return series;
        }

        return IntegratedName().IsMatch(key) ? _processors.GetValueOrDefault(ProcessorKey(processor)) : null;
    }

    /// <summary>Finds the chipset in the motherboard's name, such as "PRIME B550M-A".</summary>
    public AmdProduct? FindChipset(ComputerInfo computer)
    {
        foreach (var word in Words().Matches(computer.BoardModel?.ToUpperInvariant() ?? "").Select(match => match.Value))
        {
            // A small board adds a letter: B550M and X570I.
            if (_chipsets.TryGetValue(Key(word), out var chipset)
                || (word[^1] is 'M' or 'I' && _chipsets.TryGetValue(Key(word[..^1]), out chipset)))
            {
                return chipset;
            }
        }

        return computer.IsPortable == true && MobileProcessor().IsMatch(computer.Processor ?? "")
            ? _chipsets.GetValueOrDefault(Key(MobileChipset))
            : null;
    }

    private static string Key(string name) =>
        Spaces().Replace(Noise().Replace(name.ToLowerInvariant(), " "), " ").Trim();

    // "AMD Ryzen 7 5800H with Radeon Graphics" and "AMD Ryzen 5 5600X 6-Core Processor" both end in extra words.
    private static string ProcessorKey(string? name) => Key(ProcessorExtra().Replace(name ?? "", ""));

    private void Add(JsonElement entry)
    {
        if (entry.ValueKind != JsonValueKind.Object)
        {
            return;
        }

        var items = entry.TryGetProperty("items", out var list) && list.ValueKind == JsonValueKind.Array ? list : default;
        if (Text(entry, "title") is { } title && HttpsLink.TryCreate(Text(entry, "url"), out var link))
        {
            var isSeries = items.ValueKind == JsonValueKind.Array && items.GetArrayLength() > 0;
            var path = link.Uri.AbsolutePath;
            var isProcessor = path.Contains("/processors/", StringComparison.Ordinal);
            var group = isProcessor ? _processors
                : path.Contains("/graphics/", StringComparison.Ordinal) ? _graphics
                : path.Contains("/chipsets/", StringComparison.Ordinal) ? _chipsets
                : null;
            var key = isProcessor ? ProcessorKey(title) : Key(title);

            // An exact product is better than a series with the same name.
            if (group is not null && (!group.TryGetValue(key, out var known) || (known.IsSeries && !isSeries)))
            {
                group[key] = new AmdProduct(title, link, isSeries);
            }
        }

        if (items.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in items.EnumerateArray())
            {
                Add(item);
            }
        }
    }

    private static string? Text(JsonElement entry, string name) =>
        entry.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    [GeneratedRegex("data-component=\"coveo-browse-documentation\"\\s+data-json=\"([^\"]*)\"", RegexOptions.CultureInvariant)]
    private static partial Regex ProductList();

    [GeneratedRegex(@"\((?:tm|r)\)|[™®]|\b(?:amd|ati|series|graphics)\b", RegexOptions.CultureInvariant)]
    private static partial Regex Noise();

    [GeneratedRegex(@"\s+", RegexOptions.CultureInvariant)]
    private static partial Regex Spaces();

    [GeneratedRegex(@"^((?:mobility )?radeon hd )(\d)\d00(m?)$", RegexOptions.CultureInvariant)]
    private static partial Regex HdRange();

    // Only names used for graphics inside a processor. An unknown card must not lead to the processor's page.
    [GeneratedRegex(@"^radeon(?: (?:rx )?vega \d{1,2}| \d{3}m)?$", RegexOptions.CultureInvariant)]
    private static partial Regex IntegratedName();

    [GeneratedRegex(@"[A-Z0-9]+", RegexOptions.CultureInvariant)]
    private static partial Regex Words();

    [GeneratedRegex(@"\b(?:Ryzen|Athlon)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex MobileProcessor();

    [GeneratedRegex(@"\s+(?:with|w/|APU\b|\d+-Core).*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ProcessorExtra();
}
