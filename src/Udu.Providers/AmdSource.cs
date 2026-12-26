using Udu.Core;

namespace Udu.Providers;

/// <summary>Finds AMD's page for an exact graphics card, processor or chipset, and the version offered there.</summary>
public sealed class AmdSource(OfficialSiteClient client) : IDriverSource
{
    private const string GraphicsPackage = "AMD Software: Adrenalin Edition";
    private const string ChipsetPackage = "AMD Chipset Drivers";

    // Many parts share a page, so each is read once.
    private readonly Dictionary<string, Task<string>> _pages = [];

    public async Task<SourceAnswer> AskAsync(DriverQuestion question, CancellationToken cancellation)
    {
        ArgumentNullException.ThrowIfNull(question);

        var (maker, _, part, computer) = question;
        var isGraphics = part.Type == PartType.Graphics;
        var catalogue = AmdCatalogue.Parse(await ReadAsync(maker, maker.PageFor(part.Type), cancellation).ConfigureAwait(false));
        var product = isGraphics
            ? catalogue.FindGraphics(part.Name, computer.Processor)
            : catalogue.FindChipset(computer);
        if (product is null)
        {
            var lookFor = isGraphics ? part.Name : computer.BoardModel ?? computer.Processor ?? part.Name;
            return new SourceAnswer.ProductPage(maker.Name, maker.PageFor(part.Type), LookFor: lookFor);
        }

        if (product.IsSeries)
        {
            return new SourceAnswer.ProductPage(maker.Name, product.Page, LookFor: part.Name);
        }

        var page = AmdProductPage.Parse(await ReadAsync(maker, product.Page, cancellation).ConfigureAwait(false));
        if (page.For(computer) is not { } offer)
        {
            if (!page.HasWindowsDrivers)
            {
                await ProvePagesCanBeReadAsync(maker, catalogue, cancellation).ConfigureAwait(false);
            }

            return new SourceAnswer.NothingOffered(maker.Name);
        }

        // Other AMD parts, such as a missing sound or bus driver, come with the chipset package.
        var installed = part.Device.Driver?.PackageVersion;
        if (offer.VersionOf(isGraphics ? GraphicsPackage : ChipsetPackage) is not { } version
            || (part.Device.Driver is not null && installed is null))
        {
            return new SourceAnswer.ProductPage(
                maker.Name, product.Page, offer.IsFinal, Installed: installed, Name: isGraphics ? null : ChipsetPackage);
        }

        // AMD refuses downloads that do not start from its page, so there is no direct link.
        return new SourceAnswer.ExactDriver(maker.Name, version, product.Page, Download: null, offer.IsFinal, installed);
    }

    // A page without drivers can mean that AMD has none, or that AMD changed its site. A current product
    // always has drivers, so if none can be read for that either, nothing is known.
    private async Task ProvePagesCanBeReadAsync(Manufacturer maker, AmdCatalogue catalogue, CancellationToken cancellation)
    {
        var current = catalogue.CurrentGraphics
            ?? throw new InvalidDataException("AMD's product list has no current graphics cards.");
        var page = AmdProductPage.Parse(await ReadAsync(maker, current.Page, cancellation).ConfigureAwait(false));
        if (!page.HasWindowsDrivers)
        {
            throw new InvalidDataException("AMD's driver pages have changed.");
        }
    }

    private async Task<string> ReadAsync(Manufacturer maker, HttpsLink link, CancellationToken cancellation)
    {
        var address = link.Uri.AbsoluteUri;
        if (!_pages.TryGetValue(address, out var page))
        {
            page = client.ReadPageAsync(maker, link, cancellation);
            _pages.Add(address, page);
        }

        return await page.ConfigureAwait(false);
    }
}
