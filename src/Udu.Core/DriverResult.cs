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

    /// <summary>The manufacturer's page to open, when there is one.</summary>
    public HttpsLink? Page { get; private init; }

    /// <summary>What to look for on the page, when it is not the page for this exact product.</summary>
    public string? LookFor { get; private init; }

    /// <summary>The installer to download, when the manufacturer links one directly.</summary>
    public HttpsLink? Download { get; private init; }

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
                Manufacturer = exact.Manufacturer,
                OfferedVersion = exact.Version,
                Page = exact.Page,
                Download = exact.Download,
            },
            SourceAnswer.ProductPage page => new(
                device, page.IsFinal ? ResultKind.FinalVersion : ResultKind.ManufacturerPage)
            {
                Manufacturer = page.Manufacturer,
                Page = page.Page,
                LookFor = page.LookFor,
            },
            SourceAnswer.NothingOffered none => new(device, ResultKind.NoneAvailable)
            {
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
        if (exact.Version is null || installed.Version is null)
        {
            return ResultKind.ManufacturerPage;
        }

        return exact.Version > installed.Version ? ResultKind.UpdateAvailable : ResultKind.UpToDate;
    }
}
