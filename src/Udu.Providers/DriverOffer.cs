using System.Globalization;
using Udu.Core;

namespace Udu.Providers;

/// <summary>One driver in a PC maker's catalog, for one or more hardware IDs.</summary>
/// <param name="Name">The maker's name for it.</param>
/// <param name="Version">The version that Windows will show once it is installed.</param>
/// <param name="Released">When the maker published it.</param>
/// <param name="Page">The page that describes it, or null when there is only the general page.</param>
/// <param name="Download">The installer.</param>
/// <param name="Sha256">What the installer must match, when the maker gives it.</param>
/// <param name="Size">The installer's size in bytes, or 0 when the maker does not give it.</param>
internal sealed record DriverOffer(
    string Name, DriverVersion Version, DateOnly Released, HttpsLink? Page, HttpsLink Download, string? Sha256 = null, long Size = 0);

/// <summary>All drivers for one model of PC and one version of Windows, by hardware ID.</summary>
internal sealed class DriverOffers
{
    private readonly Dictionary<string, DriverOffer> _byId = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Adds a driver. For each hardware ID, only the newest is kept.</summary>
    public void Add(string id, DriverOffer offer)
    {
        if (!_byId.TryGetValue(id, out var known) || offer.Released > known.Released
            || (offer.Released == known.Released && offer.Version > known.Version))
        {
            _byId[id] = offer;
        }
    }

    /// <summary>The answer for a part of this PC, or null when the catalog cannot tell.</summary>
    public SourceAnswer? AnswerFor(PartToCheck part, Manufacturer maker)
    {
        // A part can have many entries, such as a chipset. The one that most needs a driver decides the result.
        var found = part.Devices
            .Where(device => device.IsMissingDriver || device.HasMakerDriver || part.Devices.Count == 1)
            .Select(device => (Device: device, Offer: Find(device)))
            .Where(entry => entry.Offer is not null)
            .OrderByDescending(entry => entry.Device.IsMissingDriver)
            .ThenByDescending(entry => entry.Device.HasMakerDriver && entry.Offer!.Version > entry.Device.Driver!.Version)
            .FirstOrDefault();
        if (found.Offer is not { } offer)
        {
            // Only for these can a missing entry mean "no driver". Catalogs write other IDs, such as SoundWire's, in another way.
            return part.Devices.All(device => device.Bus is "PCI" or "USB" or "ACPI" or "HDAUDIO")
                ? new SourceAnswer.NothingOffered(maker.Name)
                : null;
        }

        // Microsoft's own driver numbers follow Windows, so comparing them with the maker's would mean nothing.
        var isComparable = found.Device.IsMissingDriver || found.Device.HasMakerDriver;
        return new SourceAnswer.ExactDriver(
            maker.Name, isComparable ? offer.Version : null, offer.Page ?? maker.PageFor(part.Type), offer.Download,
            Installed: found.Device.Driver?.Version, Name: offer.Name,
            Installer: InstallerFile.TryCreate(maker, offer.Download, offer.Sha256, offer.Size, out var file) ? file : null);
    }

    internal static long Size(string? text) =>
        long.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var size) ? size : 0;

    internal static DateOnly Date(string? text) =>
        DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, out var date) ? DateOnly.FromDateTime(date.Date) : DateOnly.MinValue;

    // Windows lists the most exact ID first, and catalogs may name only its first or middle sections.
    private DriverOffer? Find(Device device) => device.HardwareIds
        .SelectMany(Forms)
        .OrderByDescending(form => form.Length)
        .Select(form => _byId.GetValueOrDefault(form))
        .FirstOrDefault(offer => offer is not null);

    private static IEnumerable<string> Forms(string id)
    {
        var split = id.IndexOf('\\', StringComparison.Ordinal);
        var bus = id[..(split + 1)];
        var sections = id[(split + 1)..].Split('&');
        for (var first = 0; first < sections.Length; first++)
        {
            for (var end = sections.Length; end > first; end--)
            {
                var form = string.Join('&', sections[first..end]);
                yield return form;
                if (first == 0)
                {
                    yield return bus + form;
                }
            }
        }
    }
}
