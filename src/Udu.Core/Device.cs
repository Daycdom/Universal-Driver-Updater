namespace Udu.Core;

/// <summary>One entry in Windows' list of present devices.</summary>
/// <param name="InstanceId">Windows' unique ID for this device on this PC. It can contain a serial number.</param>
/// <param name="Name">The name shown to the user.</param>
/// <param name="HardwareIds">Hardware IDs, most specific first. Empty when Windows reports none.</param>
/// <param name="Driver">The installed driver, or null when the device has none.</param>
public sealed record Device(
    string InstanceId,
    string Name,
    IReadOnlyList<string> HardwareIds,
    InstalledDriver? Driver)
{
    /// <summary>Windows' code for "the drivers for this device are not installed".</summary>
    public const int DriverNotInstalled = 28;

    /// <summary>Windows' code for "this device is disabled".</summary>
    public const int Disabled = 22;

    /// <summary>Windows' code for "this device is waiting for another device to start".</summary>
    public const int WaitsForAnother = 51;

    /// <summary>Broader IDs that a generic driver can match.</summary>
    public IReadOnlyList<string> CompatibleIds { get; init; } = [];

    /// <summary>The name in the driver package. Unlike <see cref="Name"/>, the user cannot have changed it.</summary>
    public string? Description { get; init; }

    /// <summary>The product name stored in the device itself, such as "USB Gaming Mouse".</summary>
    public string? ProductName { get; init; }

    /// <summary>The Windows setup class, such as Display or Net. Null when no driver is installed.</summary>
    public string? ClassName { get; init; }

    /// <summary>The Device Manager error code. Zero means that the device works.</summary>
    public int ProblemCode { get; init; }

    /// <summary>For network adapters, how they connect.</summary>
    public NetworkMedium Medium { get; init; }

    /// <summary>
    /// Shared by all entries that belong to one physical plug-in product. Null for parts of the PC itself.
    /// </summary>
    public Guid? ProductId { get; init; }

    /// <summary>The socket, for a USB device.</summary>
    public UsbPort? UsbPort { get; init; }

    /// <summary>True when a program created this device, so there is no hardware behind it.</summary>
    public bool IsVirtual { get; init; }

    /// <summary>True when the device needs a driver and has none.</summary>
    public bool IsMissingDriver =>
        ProblemCode == DriverNotInstalled || (Driver is null && ProblemCode is not (0 or Disabled));

    /// <summary>True when the device has a driver but Windows says that it does not work.</summary>
    public bool HasProblem => !IsMissingDriver && ProblemCode is not (0 or Disabled);

    /// <summary>True when the driver comes from a company other than Microsoft.</summary>
    public bool HasMakerDriver => Driver?.Provider is { } provider
        && !provider.Equals("Microsoft", StringComparison.OrdinalIgnoreCase);

    /// <summary>The first part of the instance ID, such as PCI or USB.</summary>
    public string Bus => InstanceId.Split('\\', 2)[0].ToUpperInvariant();
}

/// <summary>The driver Windows is using for a device now.</summary>
/// <param name="Version">The version, or null when Windows reports none or it cannot be read.</param>
/// <param name="Provider">The company named in the driver package.</param>
/// <param name="Date">The date in the driver package.</param>
public sealed record InstalledDriver(DriverVersion? Version, string? Provider, DateOnly? Date)
{
    /// <summary>
    /// The version of the manufacturer's package that the driver came in, when it differs from
    /// <see cref="Version"/> and is recorded. AMD's "26.12.1" is an example.
    /// </summary>
    public DriverVersion? PackageVersion { get; init; }
}

public enum NetworkMedium
{
    Unknown = 0,
    Wired,
    WiFi,
    Bluetooth,
}
