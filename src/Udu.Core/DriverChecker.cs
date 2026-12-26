using System.Text.Json;
using System.Xml;

namespace Udu.Core;

/// <summary>A question for one manufacturer about one part.</summary>
/// <param name="Manufacturer">Who to ask.</param>
/// <param name="Role">Why this manufacturer is asked.</param>
/// <param name="Part">The part that needs a driver.</param>
/// <param name="Computer">The PC that the part is in.</param>
public sealed record DriverQuestion(Manufacturer Manufacturer, SourceRole Role, PartToCheck Part, ComputerInfo Computer);

public enum SourceRole
{
    /// <summary>The maker of the PC or motherboard, for parts built into it.</summary>
    ComputerMaker,

    /// <summary>The maker of the chip.</summary>
    ChipMaker,

    /// <summary>The maker of a separate card.</summary>
    CardMaker,

    /// <summary>The brand of a plug-in product.</summary>
    ProductMaker,
}

/// <summary>Asks a manufacturer what it offers.</summary>
public interface IDriverSource
{
    Task<SourceAnswer> AskAsync(DriverQuestion question, CancellationToken cancellation);
}

/// <summary>The result for one part, with other official pages worth a look.</summary>
/// <param name="Part">What was checked.</param>
/// <param name="Result">What was found.</param>
/// <param name="OtherPages">Other official pages.</param>
/// <param name="Search">Finds the product's own page, when its address is not known for certain.</param>
/// <param name="IsGeneralPage">True when the result's page is not about this product, so the search is the better start.</param>
public sealed record CheckedPart(
    PartToCheck Part, DriverResult Result, IReadOnlyList<OfficialPage> OtherPages, ProductSearch? Search = null, bool IsGeneralPage = false);

public sealed record OfficialPage(string Manufacturer, HttpsLink Page);

/// <summary>Finds the driver for each part, asking the right manufacturers in the right order.</summary>
public sealed class DriverChecker(ManufacturerList manufacturers, IDriverSource source)
{
    private readonly MakerFinder _makers = new(manufacturers);

    /// <param name="scan">What to check.</param>
    /// <param name="progress">Told how many parts are done, out of how many.</param>
    /// <param name="cancellation">Stops the check.</param>
    public async Task<IReadOnlyList<CheckedPart>> CheckAsync(
        HardwareScan scan, IProgress<(int Done, int Total)>? progress = null, CancellationToken cancellation = default)
    {
        ArgumentNullException.ThrowIfNull(scan);

        var results = new List<CheckedPart>();
        var parts = PartToCheck.From(scan);
        foreach (var part in parts)
        {
            cancellation.ThrowIfCancellationRequested();
            progress?.Report((results.Count, parts.Count));
            results.Add(await CheckAsync(part, CardOf(part, parts), scan.Computer, cancellation).ConfigureAwait(false));
        }

        return results;
    }

    /// <summary>Who to ask about a part, first choice first.</summary>
    public IReadOnlyList<(Maker Maker, SourceRole Role)> MakersFor(PartToCheck part, ComputerInfo computer)
    {
        ArgumentNullException.ThrowIfNull(part);
        ArgumentNullException.ThrowIfNull(computer);

        if (part.Product is not null)
        {
            return [(_makers.OfProduct(part.Product), SourceRole.ProductMaker)];
        }

        var computerMaker = (_makers.OfComputer(computer), SourceRole.ComputerMaker);
        var chipMaker = (
            part.Type == PartType.ProcessorAndChipset && !part.IsMissingDriver
                ? _makers.OfProcessor(computer) ?? _makers.OfChip(part.Device)
                : _makers.OfChip(part.Device),
            SourceRole.ChipMaker);
        List<(Maker Maker, SourceRole Role)> order;
        if (part.Type == PartType.Graphics || MakerFinder.IsGraphicsAudio(part.Device))
        {
            // Laptop makers often customise graphics drivers, and some PC makers list the exact one for each model.
            order = computer.IsPortable == true || computerMaker.Item1.Known?.ListsDrivers == true ? [chipMaker, computerMaker] : [chipMaker];
        }
        else if (_makers.OfCard(part.Device, computer) is { } cardMaker)
        {
            order = [(cardMaker, SourceRole.CardMaker), chipMaker];
        }
        else
        {
            order = [computerMaker, chipMaker];
        }

        return [.. order.DistinctBy(entry => entry.Maker.Known?.Id ?? entry.Maker.Name)];
    }

    // The driver for a graphics card's sound output comes with the card's own, so ask about the card instead.
    private PartToCheck CardOf(PartToCheck part, IReadOnlyList<PartToCheck> parts) =>
        MakerFinder.IsGraphicsAudio(part.Device)
            ? parts.FirstOrDefault(other => other.Type == PartType.Graphics
                && _makers.OfChip(other.Device) == _makers.OfChip(part.Device)) ?? part
            : part;

    /// <param name="part">The part that the result is for.</param>
    /// <param name="subject">The part to ask about.</param>
    /// <param name="computer">The PC that the part is in.</param>
    /// <param name="cancellation">Stops the check.</param>
    private async Task<CheckedPart> CheckAsync(
        PartToCheck part, PartToCheck subject, ComputerInfo computer, CancellationToken cancellation)
    {
        var makers = MakersFor(part, computer);
        if (UsesWindowsDriver(part, makers))
        {
            return new CheckedPart(part, DriverResult.From(part.Device, new SourceAnswer.BuiltIntoWindows()), []);
        }

        SourceAnswer? best = null;
        SourceAnswer? failure = null;
        SourceAnswer? nothing = null;
        var otherPages = new List<OfficialPage>();
        var failedPages = new List<OfficialPage>();
        foreach (var (maker, role) in makers)
        {
            var answer = await AskAsync(maker, role, subject, computer, cancellation).ConfigureAwait(false);
            switch (answer)
            {
                case SourceAnswer.CheckFailed:
                    failure ??= answer;
                    if (PageOf(answer) is { } support)
                    {
                        failedPages.Add(support);
                    }

                    break;
                case SourceAnswer.NothingOffered:
                    nothing ??= answer;
                    break;
                case SourceAnswer.ExactDriver when best is SourceAnswer.ProductPage:
                    // An exact driver says more than a page to look through, so it comes first.
                    otherPages.Insert(0, PageOf(best)!);
                    best = answer;
                    break;
                case SourceAnswer.ProductPage { Name: not null } when best is SourceAnswer.ProductPage { Name: null }
                    && computer.IsPortable == false:
                    // The same goes for the page of one driver. Laptop makers customise theirs, so there the laptop's page stays first.
                    otherPages.Insert(0, PageOf(best)!);
                    best = answer;
                    break;
                default:
                    if (best is not null && PageOf(answer) is { } page)
                    {
                        otherPages.Add(page);
                    }

                    best ??= answer;
                    break;
            }
        }

        if (best is not null)
        {
            // This program could not read these, but the user still can.
            otherPages.AddRange(failedPages);
        }

        // One failed check is enough to make "none available" unproven, so a failure outranks it.
        var final = best ?? failure ?? nothing ?? new SourceAnswer.CheckFailed(CheckFailure.UnknownManufacturer);
        var result = DriverResult.From(part.Device, final);
        var asked = makers.Select(entry => entry.Maker.Known).FirstOrDefault(maker => maker?.Name == result.Manufacturer);
        return new CheckedPart(
            part, result, otherPages, asked is null ? null : ProductSearch.For(asked, result.LookFor),
            asked is not null && result.Page == asked.PageFor(subject.Type));
    }

    private async Task<SourceAnswer> AskAsync(
        Maker maker, SourceRole role, PartToCheck part, ComputerInfo computer, CancellationToken cancellation)
    {
        if (maker.Known is not { } known)
        {
            return new SourceAnswer.CheckFailed(
                maker.Name is null ? CheckFailure.UnknownManufacturer : CheckFailure.UnsupportedManufacturer, maker.Name);
        }

        SourceAnswer answer;
        try
        {
            answer = await source.AskAsync(new DriverQuestion(known, role, part, computer), cancellation)
                .ConfigureAwait(false);
        }
        catch (Exception e) when (e is HttpRequestException or IOException
            || (e is OperationCanceledException && !cancellation.IsCancellationRequested))
        {
            return Failed(CheckFailure.SourceUnreachable);
        }
        catch (UnofficialLinkException)
        {
            return Failed(CheckFailure.UnofficialLink);
        }
        catch (Exception e) when (e is JsonException or XmlException or InvalidDataException or FormatException)
        {
            return Failed(CheckFailure.UnreadableResponse);
        }

        // The last line of defence: whatever a source says, only the manufacturer's own sites are ever shown.
        return LinksIn(answer).All(known.Owns) ? answer : Failed(CheckFailure.UnofficialLink);

        SourceAnswer.CheckFailed Failed(CheckFailure reason) => new(reason, known.Name, known.PageFor(part.Type));
    }

    // Windows' own driver is all that these parts need, unless a maker's driver is already in use or none is.
    private static bool UsesWindowsDriver(PartToCheck part, IReadOnlyList<(Maker Maker, SourceRole Role)> makers)
    {
        // Parts that Hyper-V simulates. Windows holds every driver that exists for them.
        if (part.Device.HardwareIds.Any(id => id.StartsWith(@"VMBUS\", StringComparison.OrdinalIgnoreCase)))
        {
            return true;
        }

        if (part.IsMissingDriver || part.Devices.Any(device => device.HasMakerDriver))
        {
            return false;
        }

        if (part.Product is not null)
        {
            return makers[0].Maker.Name is null || part.Type is PartType.Usb or PartType.Storage;
        }

        return part.Type is PartType.Storage or PartType.Usb or PartType.Mouse or PartType.Keyboard
            or PartType.OtherInput or PartType.Monitor or PartType.Other;
    }

    private static IEnumerable<HttpsLink> LinksIn(SourceAnswer answer) => answer switch
    {
        SourceAnswer.ExactDriver exact =>
            new[] { exact.Page, exact.Download, exact.Installer?.Link }.OfType<HttpsLink>(),
        SourceAnswer.ProductPage page => [page.Page],
        SourceAnswer.CheckFailed { SupportPage: { } page } => [page],
        _ => [],
    };

    private static OfficialPage? PageOf(SourceAnswer answer) => answer switch
    {
        SourceAnswer.ExactDriver exact => new(exact.Manufacturer, exact.Page),
        SourceAnswer.ProductPage page => new(page.Manufacturer, page.Page),
        SourceAnswer.CheckFailed { Manufacturer: { } maker, SupportPage: { } page } => new(maker, page),
        _ => null,
    };
}
