namespace Udu.Core;

/// <summary>
/// What came back when a manufacturer was asked about one device. "The manufacturer has nothing" and
/// "we could not find out" are different types, so one cannot be mistaken for the other.
/// </summary>
public abstract record SourceAnswer
{
    /// <summary>For <see cref="ProductPage"/>, when Windows does not know the model's real name.</summary>
    public const string ModelOnLabel = "the model on its label";

    private SourceAnswer()
    {
    }

    /// <summary>The official source was reached and lists this exact driver.</summary>
    /// <param name="Manufacturer">The manufacturer's name.</param>
    /// <param name="Version">The offered version, or null when it cannot be compared with Windows' version.</param>
    /// <param name="Page">The page that describes the driver.</param>
    /// <param name="Download">The installer itself, or null when it can be downloaded only from the page.</param>
    /// <param name="IsFinal">True when the manufacturer has said that no more drivers are coming.</param>
    /// <param name="Installed">
    /// The installed version in the manufacturer's own numbering, when that differs from Windows' numbering.
    /// </param>
    /// <param name="Name">The manufacturer's name for the driver, such as "Intel Serial IO Driver".</param>
    /// <param name="Installer">The installer again, when this program can download and check it itself.</param>
    public sealed record ExactDriver(
        string Manufacturer, DriverVersion? Version, HttpsLink Page, HttpsLink? Download, bool IsFinal = false,
        DriverVersion? Installed = null, string? Name = null, InstallerFile? Installer = null)
        : SourceAnswer;

    /// <summary>The manufacturer has a driver page for the user to look at.</summary>
    /// <param name="Manufacturer">The manufacturer's name.</param>
    /// <param name="Page">The page to open.</param>
    /// <param name="IsFinal">True when the manufacturer has said that no more drivers are coming.</param>
    /// <param name="LookFor">
    /// What to look for on the page. Null when the page is already the one for this exact product.
    /// </param>
    /// <param name="Installed">
    /// The installed version in the manufacturer's own numbering, when that differs from Windows' numbering.
    /// </param>
    /// <param name="Name">
    /// The driver's name, when the page is the download page of the one driver that this part needs.
    /// </param>
    /// <param name="IsForProduct">True when the page is the one for the product in <paramref name="LookFor"/>.</param>
    public sealed record ProductPage(
        string Manufacturer, HttpsLink Page, bool IsFinal = false, string? LookFor = null, DriverVersion? Installed = null,
        string? Name = null, bool IsForProduct = false)
        : SourceAnswer;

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

    /// <summary>The source gave a link that does not lead to one of the manufacturer's own sites.</summary>
    UnofficialLink,
}
