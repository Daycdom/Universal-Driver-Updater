using System.Text.RegularExpressions;
using System.Xml;
using Udu.Core;

namespace Udu.Providers;

/// <summary>Finds drivers in the catalogs that Dell publishes for driver tools: an index, and one catalog per model.</summary>
public sealed partial class DellSource(CatalogStore catalogs) : IDriverSource
{
    private const string Site = "https://downloads.dell.com/";
    private static readonly TimeSpan IndexAge = TimeSpan.FromDays(1);
    private static readonly TimeSpan ModelAge = TimeSpan.FromDays(30); // The index gives a new address for each change.
    private readonly SupportPageSource _supportPage = new();

    public async Task<SourceAnswer> AskAsync(DriverQuestion question, CancellationToken cancellation)
    {
        ArgumentNullException.ThrowIfNull(question);

        var (maker, role, part, computer) = question;
        if (role != SourceRole.ComputerMaker || computer.ModelCode is not { } code || !SystemId().IsMatch(code)
            || WindowsName(computer) is not { } windows)
        {
            return await _supportPage.AskAsync(question, cancellation).ConfigureAwait(false);
        }

        var index = await catalogs.ReadAsync(
            maker, Link("catalog/CatalogIndexPC.cab"), IndexAge, ReadIndex, null, cancellation).ConfigureAwait(false);
        if (!index.TryGetValue(code, out var model))
        {
            // Dell's index leaves out some models that its site does have, so this proves nothing.
            return await _supportPage.AskAsync(question, cancellation).ConfigureAwait(false);
        }

        var drivers = await catalogs.ReadAsync(
            maker, Link(model.Path), ModelAge, ReadModel, model.Sha256, cancellation).ConfigureAwait(false);
        return drivers.GetValueOrDefault(windows, new DriverOffers()).AnswerFor(part, maker)
            ?? await _supportPage.AskAsync(question, cancellation).ConfigureAwait(false);
    }

    internal static Dictionary<string, (string Path, string? Sha256)> ReadIndex(byte[] cabinet)
    {
        var models = new Dictionary<string, (string, string?)>(StringComparer.OrdinalIgnoreCase);
        foreach (XmlElement group in Load(cabinet).GetElementsByTagName("GroupManifest"))
        {
            var catalog = group.GetElementsByTagName("ManifestInformation").OfType<XmlElement>().FirstOrDefault();
            if (catalog?.GetAttribute("path") is { Length: > 0 } path)
            {
                foreach (XmlElement model in group.GetElementsByTagName("Model"))
                {
                    models[model.GetAttribute("systemID")] = (path, catalog.GetElementsByTagName("Hash").OfType<XmlElement>()
                        .FirstOrDefault(hash => hash.GetAttribute("algorithm") == "SHA256")?.InnerText);
                }
            }
        }

        return models.Count > 0 ? models : throw new InvalidDataException("Dell's index lists no models.");
    }

    internal static Dictionary<string, DriverOffers> ReadModel(byte[] cabinet)
    {
        var components = Load(cabinet).GetElementsByTagName("SoftwareComponent").OfType<XmlElement>().ToList();
        if (components.Count == 0)
        {
            throw new InvalidDataException("Dell's catalog for this model is empty.");
        }

        var byWindows = new Dictionary<string, DriverOffers>(StringComparer.OrdinalIgnoreCase);
        foreach (var component in components.Where(IsDriver))
        {
            var systems = component.GetElementsByTagName("SupportedOperatingSystems").OfType<XmlElement>()
                .SelectMany(list => list.GetElementsByTagName("OperatingSystem").OfType<XmlElement>())
                .Select(system => system.InnerText.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            foreach (var (id, offer) in OffersIn(component))
            {
                foreach (var system in systems)
                {
                    if (!byWindows.TryGetValue(system, out var offers))
                    {
                        byWindows[system] = offers = new DriverOffers();
                    }

                    offers.Add(id, offer);
                }
            }
        }

        return byWindows;
    }

    private static bool IsDriver(XmlElement component) => component.GetElementsByTagName("ComponentType")
        .OfType<XmlElement>().Any(type => type.GetAttribute("value") == "DRVR");

    private static IEnumerable<(string Id, DriverOffer Offer)> OffersIn(XmlElement component)
    {
        if (!HttpsLink.TryCreate(Site + component.GetAttribute("path"), out var download))
        {
            yield break;
        }

        var release = component.GetAttribute("releaseID");
        HttpsLink.TryCreate($"https://www.dell.com/support/home/en-us/drivers/driversdetails?driverid={release}", out var page);
        var name = component.GetElementsByTagName("Name").OfType<XmlElement>().FirstOrDefault()?.InnerText.Trim() ?? "";
        var released = DriverOffers.Date(component.GetAttribute("dateTime"));

        var size = DriverOffers.Size(component.GetAttribute("size"));
        var sha256 = component.GetElementsByTagName("Hash").OfType<XmlElement>()
            .FirstOrDefault(hash => hash.GetAttribute("algorithm") == "SHA256")?.InnerText.Trim();

        // "extension" and "component" entries are add-ons. Windows shows the version of the "base" driver.
        foreach (var device in component.GetElementsByTagName("Device").OfType<XmlElement>()
            .Where(device => device.GetAttribute("infType") is "" or "base"))
        {
            if (!DriverVersion.TryParse(device.GetAttribute("version"), out var version))
            {
                continue;
            }

            var offer = new DriverOffer(name, version, released, release.Length > 0 ? page : null, download, sha256, size);
            foreach (var id in IdsOf(device))
            {
                yield return (id, offer);
            }
        }
    }

    private static IEnumerable<string> IdsOf(XmlElement device)
    {
        foreach (var pci in device.GetElementsByTagName("PCIInfo").OfType<XmlElement>())
        {
            var id = $"VEN_{pci.GetAttribute("vendorID")}&DEV_{pci.GetAttribute("deviceID")}";
            var (card, vendor) = (pci.GetAttribute("subDeviceID"), pci.GetAttribute("subVendorID"));
            if (card.Length == 0 || vendor.Length == 0)
            {
                yield return id;
                continue;
            }

            // PCI devices name the card first, and audio devices the vendor.
            yield return $"{id}&SUBSYS_{card}{vendor}";
            yield return $"{id}&SUBSYS_{vendor}{card}";
        }

        foreach (var other in device.GetElementsByTagName("Generic").OfType<XmlElement>())
        {
            yield return other.InnerText.Trim();
        }
    }

    /// <summary>Dell's name for this PC's Windows.</summary>
    private static string? WindowsName(ComputerInfo computer) =>
        (WindowsRelease.Of(computer), computer.Architecture?.ToUpperInvariant()) switch
        {
            (11, "X64") => "Windows 11",
            (11, "ARM64") => "Windows 11 ARM64",
            (10, "X64") => "Windows 10 64-Bit",
            (10, "X86") => "Windows 10 32-Bit",
            _ => null,
        };

    private static XmlDocument Load(byte[] cabinet) => CatalogXml.Load(Cabinet.ReadXml(cabinet));

    private static HttpsLink Link(string path) => HttpsLink.TryCreate(Site + path, out var link)
        ? link
        : throw new InvalidDataException("Dell's index has a link that cannot be used.");

    [GeneratedRegex("^[0-9A-F]{4}$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SystemId();
}
