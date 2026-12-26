namespace Udu.Core;

/// <summary>One piece of hardware that Windows reports as present.</summary>
/// <param name="InstanceId">Windows' unique ID for this device on this PC.</param>
/// <param name="Name">The name shown to the user.</param>
/// <param name="HardwareIds">Hardware IDs, most specific first. Empty when Windows reports none.</param>
/// <param name="Driver">The installed driver, or null when the device has none.</param>
public sealed record Device(
    string InstanceId,
    string Name,
    IReadOnlyList<string> HardwareIds,
    InstalledDriver? Driver);

/// <summary>The driver Windows is using for a device now.</summary>
/// <param name="Version">The version, or null when Windows reports none or it cannot be read.</param>
/// <param name="Provider">The company named in the driver package.</param>
/// <param name="Date">The date in the driver package.</param>
public sealed record InstalledDriver(DriverVersion? Version, string? Provider, DateOnly? Date);
