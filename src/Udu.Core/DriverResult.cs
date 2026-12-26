namespace Udu.Core;

/// <summary>The seven results a user can see for a device.</summary>
public enum ResultKind
{
    CouldNotCheck = 0,
    UpdateAvailable,
    UpToDate,
    ManufacturerPage,
    FinalVersion,
    NoneAvailable,
    ProvidedByWindows,
}

/// <summary>What the user is told about one device. Created only by <see cref="From"/>.</summary>
public sealed record DriverResult
{
    private DriverResult(Device device, ResultKind kind)
    {
        Device = device;
        Kind = kind;
    }

    public Device Device { get; }

    public ResultKind Kind { get; }

    public string? Manufacturer { get; private init; }

    public DriverVersion? OfferedVersion { get; private init; }

    /// <summary>The manufacturer's name for the offered driver, when known.</summary>
    public string? DriverName { get; private init; }

    /// <summary>The installed version, in the manufacturer's own numbering when that is known.</summary>
    public DriverVersion? InstalledVersion { get; private init; }

    /// <summary>The manufacturer's page to open, when there is one.</summary>
    public HttpsLink? Page { get; private init; }

    /// <summary>What to look for on the page, when it is not the page of this exact driver.</summary>
    public string? LookFor { get; private init; }

    /// <summary>True when the page is the one for the product in <see cref="LookFor"/>.</summary>
    public bool IsForProduct { get; private init; }

    /// <summary>The installer to download, when the manufacturer links one directly.</summary>
    public HttpsLink? Download { get; private init; }

    /// <summary>The installer, when this program can download and check it itself.</summary>
    public InstallerFile? Installer { get; private init; }

    /// <summary>Set only when <see cref="Kind"/> is <see cref="ResultKind.CouldNotCheck"/>.</summary>
    public CheckFailure? Failure { get; private init; }

    public static DriverResult From(Device device, SourceAnswer answer)
    {
        ArgumentNullException.ThrowIfNull(device);
        ArgumentNullException.ThrowIfNull(answer);

        return answer switch
        {
            SourceAnswer.ExactDriver exact => new(device, KindOf(exact, device.Driver))
            {
                InstalledVersion = InstalledIn(exact.Installed),
                Manufacturer = exact.Manufacturer,
                OfferedVersion = exact.Version,
                DriverName = exact.Name,
                Page = exact.Page,
                Download = exact.Download,
                Installer = exact.Installer,
            },
            SourceAnswer.ProductPage page => new(
                device, page.IsFinal ? ResultKind.FinalVersion : ResultKind.ManufacturerPage)
            {
                InstalledVersion = InstalledIn(page.Installed),
                Manufacturer = page.Manufacturer,
                Page = page.Page,
                DriverName = page.Name,
                LookFor = page.LookFor,
                IsForProduct = page.IsForProduct,
            },
            SourceAnswer.NothingOffered none => new(device, ResultKind.NoneAvailable)
            {
                InstalledVersion = InstalledIn(null),
                Manufacturer = none.Manufacturer,
            },
            SourceAnswer.BuiltIntoWindows => new(device, ResultKind.ProvidedByWindows),
            SourceAnswer.CheckFailed failed => new(device, ResultKind.CouldNotCheck)
            {
                Manufacturer = failed.Manufacturer,
                Page = failed.SupportPage,
                Failure = failed.Reason,
            },
            _ => throw new ArgumentException($"Unhandled answer: {answer.GetType().Name}", nameof(answer)),
        };

        DriverVersion? InstalledIn(DriverVersion? ownNumbering) =>
            device.Driver is null ? null : ownNumbering ?? device.Driver.Version;
    }

    private static ResultKind KindOf(SourceAnswer.ExactDriver exact, InstalledDriver? installed)
    {
        if (exact.IsFinal)
        {
            return ResultKind.FinalVersion;
        }

        if (installed is null)
        {
            return ResultKind.UpdateAvailable;
        }

        // Without two comparable versions, saying "update" or "up to date" would be a guess.
        if (exact.Version is null || (exact.Installed ?? installed.Version) is not { } current)
        {
            return ResultKind.ManufacturerPage;
        }

        return exact.Version > current ? ResultKind.UpdateAvailable : ResultKind.UpToDate;
    }
}
