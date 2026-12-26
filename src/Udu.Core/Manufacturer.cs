using System.Text.Json;
using System.Text.RegularExpressions;

namespace Udu.Core;

/// <summary>A manufacturer whose official sites are known.</summary>
public sealed record Manufacturer
{
    public required string Id { get; init; }

    public required string Name { get; init; }

    /// <summary>The sites this manufacturer owns. Links to any other site are refused.</summary>
    public required IReadOnlyList<string> Domains { get; init; }

    /// <summary>The page where a user can look for a driver.</summary>
    public required string Page { get; init; }

    /// <summary>More specific pages for some types of part.</summary>
    public IReadOnlyDictionary<PartType, string> Pages { get; init; } = new Dictionary<PartType, string>();

    /// <summary>Names that hardware and drivers use for this manufacturer.</summary>
    public required IReadOnlyList<string> Names { get; init; }

    /// <summary>True for makers of complete PCs or motherboards.</summary>
    public bool MakesComputers { get; init; }

    /// <summary>True when this maker lists the exact drivers for each model of PC, in a form that this program reads.</summary>
    public bool ListsDrivers { get; init; }

    /// <summary>True when other companies build this maker's chips into their products.</summary>
    public bool MakesChips { get; init; }

    /// <summary>
    /// The company names in the digital signatures on this maker's downloads. Without one, this program opens none of them.
    /// </summary>
    public IReadOnlyList<string> Signatures { get; init; } = [];

    public MakerCodes Codes { get; init; } = new();

    /// <summary>True when the link leads to one of this manufacturer's own sites.</summary>
    public bool Owns(HttpsLink link)
    {
        ArgumentNullException.ThrowIfNull(link);

        // IdnHost is what the browser really connects to, so look-alike letters cannot pass.
        var host = link.Uri.IdnHost.TrimEnd('.');
        return link.Uri.IsDefaultPort && Domains.Any(domain =>
            host.Equals(domain, StringComparison.OrdinalIgnoreCase)
            || host.EndsWith("." + domain, StringComparison.OrdinalIgnoreCase));
    }

    public HttpsLink PageFor(PartType type) =>
        HttpsLink.TryCreate(Pages.GetValueOrDefault(type, Page), out var link) && Owns(link)
            ? link
            : throw new InvalidOperationException($"The page for {Name} is not on its own site.");
}

/// <summary>The codes that identify a manufacturer in hardware IDs.</summary>
public sealed record MakerCodes
{
    public IReadOnlyList<string> Pci { get; init; } = [];

    public IReadOnlyList<string> Usb { get; init; } = [];

    /// <summary>The start of an ACPI ID, such as INTC.</summary>
    public IReadOnlyList<string> Acpi { get; init; } = [];

    /// <summary>The three letters that start a monitor's ID.</summary>
    public IReadOnlyList<string> Monitor { get; init; } = [];
}

/// <summary>All manufacturers whose official sites are known.</summary>
public sealed class ManufacturerList
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow,
        RespectNullableAnnotations = true,
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter<PartType>() },
    };

    private readonly List<(Regex Name, Manufacturer Maker)> _names;

    public ManufacturerList(IReadOnlyList<Manufacturer> all)
    {
        ArgumentNullException.ThrowIfNull(all);

        All = all;

        // Whole words only: "HP" must not match "HPE" or "Graphpad". Longer names are more certain, so they go first.
        _names = [.. all
            .SelectMany(maker => maker.Names.Select(name => (Name: name, Maker: maker)))
            .OrderByDescending(pair => pair.Name.Length)
            .Select(pair => (
                new Regex($@"(?<![\p{{L}}\p{{N}}]){Regex.Escape(pair.Name)}(?![\p{{L}}\p{{N}}])",
                    RegexOptions.IgnoreCase | RegexOptions.CultureInvariant),
                pair.Maker))];
    }

    public static ManufacturerList Default { get; } = Load();

    public IReadOnlyList<Manufacturer> All { get; }

    public Manufacturer? ByName(string? text) => string.IsNullOrWhiteSpace(text)
        ? null
        : _names.Find(pair => pair.Name.IsMatch(text)).Maker;

    public Manufacturer? ByPci(string? code) => ByCode(code, maker => maker.Codes.Pci);

    public Manufacturer? ByUsb(string? code) => ByCode(code, maker => maker.Codes.Usb);

    public Manufacturer? ByAcpi(string? code) => ByCode(code, maker => maker.Codes.Acpi);

    public Manufacturer? ByMonitor(string? code) => ByCode(code, maker => maker.Codes.Monitor);

    private Manufacturer? ByCode(string? code, Func<Manufacturer, IReadOnlyList<string>> codes) => code is null
        ? null
        : All.FirstOrDefault(maker => codes(maker).Contains(code, StringComparer.OrdinalIgnoreCase));

    private static ManufacturerList Load()
    {
        using var stream = typeof(ManufacturerList).Assembly.GetManifestResourceStream("manufacturers.json")
            ?? throw new InvalidOperationException("The list of manufacturers is missing from the program.");
        return new ManufacturerList(JsonSerializer.Deserialize<List<Manufacturer>>(stream, Options)!);
    }
}
