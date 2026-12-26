namespace Udu.Core;

/// <summary>
/// What came back when a manufacturer was asked about one device. "The manufacturer has nothing" and
/// "we could not find out" are different types, so one cannot be mistaken for the other.
/// </summary>
public abstract record SourceAnswer
{
    private SourceAnswer()
    {
    }

    /// <summary>The official source was reached and lists this exact driver.</summary>
    /// <param name="Manufacturer">The manufacturer's name.</param>
    /// <param name="Version">The offered version, or null when it cannot be compared with Windows' version.</param>
    /// <param name="Page">The page that describes the driver.</param>
    /// <param name="Download">The installer itself.</param>
    /// <param name="IsFinal">True when the manufacturer has said that no more drivers are coming.</param>
    public sealed record ExactDriver(
        string Manufacturer, DriverVersion? Version, HttpsLink Page, HttpsLink Download, bool IsFinal = false)
        : SourceAnswer;

    /// <summary>The official source was reached and has a driver page for the product.</summary>
    public sealed record ProductPage(string Manufacturer, HttpsLink Page, bool IsFinal = false) : SourceAnswer;

    /// <summary>The official source was reached and offers no driver for this device.</summary>
    public sealed record NothingOffered(string Manufacturer) : SourceAnswer;

    /// <summary>The device needs only the driver that comes with Windows.</summary>
    public sealed record BuiltIntoWindows : SourceAnswer;

    /// <summary>The check did not finish, so nothing is known about what the manufacturer offers.</summary>
    /// <param name="Reason">Why the check did not finish.</param>
    /// <param name="Manufacturer">The manufacturer, when known.</param>
    /// <param name="SupportPage">The manufacturer's support page, when known.</param>
    public sealed record CheckFailed(
        CheckFailure Reason, string? Manufacturer = null, HttpsLink? SupportPage = null) : SourceAnswer;
}

/// <summary>Why a check did not finish.</summary>
public enum CheckFailure
{
    /// <summary>No reason was recorded.</summary>
    Unknown = 0,

    /// <summary>The manufacturer could not be worked out from the hardware.</summary>
    UnknownManufacturer,

    /// <summary>The manufacturer is known, but this tool cannot look up its drivers.</summary>
    UnsupportedManufacturer,

    /// <summary>No connection, a timeout or a server error.</summary>
    SourceUnreachable,

    /// <summary>The source replied with something that could not be read.</summary>
    UnreadableResponse,
}
