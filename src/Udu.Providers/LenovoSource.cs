using System.Net;
using System.Text.RegularExpressions;
using System.Xml;
using Udu.Core;

namespace Udu.Providers;

/// <summary>Finds drivers in the catalogs that Lenovo publishes for driver tools: a list per model, and a file per driver.</summary>
public sealed partial class LenovoSource(CatalogStore catalogs) : IDriverSource
{
    private const int DriverPackage = 2;
    private const int AtTheSameTime = 4;
    private static readonly TimeSpan ListAge = TimeSpan.FromDays(1);
    private static readonly TimeSpan PackageAge = TimeSpan.FromDays(30); // The list says when a file has changed.
    private readonly SupportPageSource _supportPage = new();
    private readonly Dictionary<string, Task<DriverOffers?>> _models = [];

    public async Task<SourceAnswer> AskAsync(DriverQuestion question, CancellationToken cancellation)
    {
        ArgumentNullException.ThrowIfNull(question);

        var (maker, role, part, computer) = question;

        // The first four characters of Lenovo's model name are the machine type, such as 21CB in "21CBCTO1WW".
        var type = MachineType().Match(computer.Model ?? "").Groups[1].Value.ToUpperInvariant();
        if (role != SourceRole.ComputerMaker || type.Length == 0 || WindowsRelease.Of(computer) is not { } windows)
        {
            return await _supportPage.AskAsync(question, cancellation).ConfigureAwait(false);
        }

        if (!_models.TryGetValue(type, out var model))
        {
            _models[type] = model = ReadModelAsync(maker, type, windows, cancellation);
        }

        return (await model.ConfigureAwait(false))?.AnswerFor(part, maker)
            ?? await _supportPage.AskAsync(question, cancellation).ConfigureAwait(false);
    }

    /// <summary>Returns null when Lenovo has no list for this model, which proves nothing about its site.</summary>
    private async Task<DriverOffers?> ReadModelAsync(Manufacturer maker, string type, int windows, CancellationToken cancellation)
    {
        IReadOnlyList<(HttpsLink Link, string? Sha256)>? list = null;
        try
        {
            list = await ReadListAsync(windows).ConfigureAwait(false);
        }
        catch (HttpRequestException e) when (e.StatusCode == HttpStatusCode.NotFound)
        {
            try
            {
                // An older model can have a list for Windows 10 only. Then Lenovo offers nothing for Windows 11.
                _ = windows == 11 ? await ReadListAsync(10).ConfigureAwait(false) : null;
            }
            catch (HttpRequestException other) when (other.StatusCode == HttpStatusCode.NotFound)
            {
                return null;
            }

            return windows == 11 ? new DriverOffers() : null;
        }

        var packages = new IEnumerable<(string Id, DriverOffer Offer)>[list.Count];
        await Parallel.ForAsync(
            0,
            list.Count,
            new ParallelOptions { MaxDegreeOfParallelism = AtTheSameTime, CancellationToken = cancellation },
            async (i, stop) => packages[i] = await catalogs.ReadAsync(
                maker, list[i].Link, PackageAge, content => ReadPackage(content, list[i].Link), list[i].Sha256, stop)
                .ConfigureAwait(false)).ConfigureAwait(false);

        var offers = new DriverOffers();
        foreach (var (id, offer) in packages.SelectMany(package => package))
        {
            offers.Add(id, offer);
        }

        return offers;

        async Task<IReadOnlyList<(HttpsLink, string?)>> ReadListAsync(int release) =>
            HttpsLink.TryCreate($"https://download.lenovo.com/catalog/{type}_Win{release}.xml", out var link)
                ? await catalogs.ReadAsync(maker, link, ListAge, ReadList, null, cancellation).ConfigureAwait(false)
                : throw new InvalidDataException("This is not a Lenovo model.");
    }

    internal static IReadOnlyList<(HttpsLink Link, string? Sha256)> ReadList(byte[] content)
    {
        var packages = new List<(HttpsLink, string?)>();
        var list = CatalogXml.Load(content);
        if (list.DocumentElement?.Name != "packages")
        {
            throw new InvalidDataException("This is not a list of Lenovo's drivers.");
        }

        foreach (XmlElement package in list.GetElementsByTagName("package"))
        {
            // BIOS updates are not drivers, and a wrong one can stop a PC from starting.
            if (!(Text(package, "category") ?? "").Contains("BIOS", StringComparison.OrdinalIgnoreCase)
                && HttpsLink.TryCreate(Text(package, "location"), out var link))
            {
                packages.Add((link, Text(package, "checksum")));
            }
        }

        // Lenovo answers with an empty list for models that are too old for this version of Windows.
        return packages;
    }

    internal static IReadOnlyList<(string Id, DriverOffer Offer)> ReadPackage(byte[] content, HttpsLink source)
    {
        var package = CatalogXml.Load(content);
        if (package.GetElementsByTagName("PackageType").OfType<XmlElement>().FirstOrDefault()?.GetAttribute("type") != $"{DriverPackage}"
            || FileIn(package, "Installer", source) is not { } download)
        {
            return [];
        }

        var name = TitleEnd().Replace(package.GetElementsByTagName("Title").OfType<XmlElement>().FirstOrDefault()?.InnerText.Trim() ?? "", "");
        var released = DriverOffers.Date(Text(package.DocumentElement!, "ReleaseDate"));
        var installer = package.GetElementsByTagName("Installer").OfType<XmlElement>().First();
        var (sha256, size) = (Text(installer, "CRC"), DriverOffers.Size(Text(installer, "Size"))); // The "CRC" is a SHA-256.
        var page = FileIn(package, "Readme", source);

        // Lenovo's test for "is it installed" names each hardware ID with the version that Windows shows for it.
        return [.. package.GetElementsByTagName("DetectInstall").OfType<XmlElement>()
            .SelectMany(test => test.GetElementsByTagName("_Driver").OfType<XmlElement>())
            .SelectMany(driver => DriverVersion.TryParse(Text(driver, "Version")?.Split('^')[0], out var version)
                ? driver.GetElementsByTagName("HardwareID").OfType<XmlElement>()
                    .Select(id => (id.InnerText.Trim(), new DriverOffer(name, version, released, page, download, sha256, size)))
                : [])];
    }

    private static HttpsLink? FileIn(XmlDocument package, string group, HttpsLink source)
    {
        var name = package.GetElementsByTagName(group).OfType<XmlElement>()
            .SelectMany(files => files.GetElementsByTagName("Name").OfType<XmlElement>()).FirstOrDefault()?.InnerText.Trim();
        return !string.IsNullOrEmpty(name) && FileName().IsMatch(name)
            && HttpsLink.TryCreate(new Uri(source.Uri, name).AbsoluteUri, out var link)
                ? link
                : null;
    }

    private static string? Text(XmlElement parent, string name) =>
        parent.GetElementsByTagName(name).OfType<XmlElement>().FirstOrDefault()?.InnerText.Trim();

    [GeneratedRegex("^([0-9A-Z]{4})[0-9A-Z]{0,6}$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex MachineType();

    [GeneratedRegex(@"^[\w.-]+$", RegexOptions.CultureInvariant)]
    private static partial Regex FileName();

    // Titles end in the supported versions of Windows: "Intel Serial IO Driver - 10 (20H2 or Later)/11"
    // or "Realtek Audio Driver - Win11".
    [GeneratedRegex(@"\s+-\s+(?:Win(?:dows)?\s*)?(?:10|11)\b.*$", RegexOptions.CultureInvariant)]
    private static partial Regex TitleEnd();
}
