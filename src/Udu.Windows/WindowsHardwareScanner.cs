using System.ComponentModel;
using System.Globalization;
using System.Security;
using Microsoft.Win32;
using Udu.Core;

namespace Udu.Windows;

/// <summary>Reads present devices and their drivers from Windows. Changes nothing and needs no administrator rights.</summary>
public static class WindowsHardwareScanner
{
    // Windows gives this ID to everything built into the PC.
    private static readonly Guid ThisPc = new("00000000-0000-0000-ffff-ffffffffffff");

    /// <exception cref="Win32Exception">Windows did not return its device list.</exception>
    public static HardwareScan Scan() => new(
        ComputerReader.Read(),
        DeviceTree.Complete([.. PresentInstanceIds().Select(ReadDevice).OfType<(Device, string?)>()]));

    internal static IReadOnlyList<string> PresentInstanceIds()
    {
        // The list can grow between asking for its size and reading it, so try again when that happens.
        for (var attempt = 0; attempt < 10; attempt++)
        {
            Check(NativeMethods.GetDeviceIdListSize(out var length, null, NativeMethods.PresentDevicesOnly));
            var buffer = new char[length];
            var status = NativeMethods.GetDeviceIdList(null, buffer, length, NativeMethods.PresentDevicesOnly);
            if (status == NativeMethods.BufferTooSmall)
            {
                continue;
            }

            Check(status);
            return new string(buffer).Split('\0', StringSplitOptions.RemoveEmptyEntries);
        }

        throw new Win32Exception("The list of devices kept changing. Try again in a moment.");
    }

    /// <summary>Returns null when the device was unplugged during the scan.</summary>
    internal static (Device Device, string? ParentId)? ReadDevice(string instanceId)
    {
        if (NativeMethods.LocateDevice(out var handle, instanceId, 0) != NativeMethods.Success)
        {
            return null;
        }

        var description = Read(handle, PropertyKey.Description).AsString();
        var productName = Read(handle, PropertyKey.ProductName).AsString();
        var className = Read(handle, PropertyKey.ClassName).AsString();
        var driverKey = Read(handle, PropertyKey.DriverKey).AsString();
        var productId = Read(handle, PropertyKey.ProductId).AsGuid();

        var device = new Device(
            instanceId,
            Read(handle, PropertyKey.FriendlyName).AsString() ?? description ?? productName ?? "Unknown device",
            Read(handle, PropertyKey.HardwareIds).AsStringList(),
            ReadDriver(handle, driverKey, className))
        {
            CompatibleIds = Read(handle, PropertyKey.CompatibleIds).AsStringList(),
            Description = description,
            ProductName = productName,
            ClassName = className,
            ProblemCode = ReadProblem(handle),
            Medium = string.Equals(className, "Net", StringComparison.OrdinalIgnoreCase)
                ? ReadMedium(driverKey)
                : NetworkMedium.Unknown,
            UsbPort = UsbPort.Parse(Read(handle, PropertyKey.Location).AsString()),
            ProductId = productId == ThisPc || productId == Guid.Empty ? null : productId,
        };
        return (device, Read(handle, PropertyKey.Parent).AsString());
    }

    internal static NetworkMedium MediumFrom(string? interfaceType, string? physicalType) =>
        (interfaceType?.Trim(), physicalType?.Trim()) switch
        {
            (_, "10") => NetworkMedium.Bluetooth,
            ("71", _) or (_, "1" or "9") => NetworkMedium.WiFi,
            ("6", _) or (_, "14") => NetworkMedium.Wired,
            _ => NetworkMedium.Unknown,
        };

    // The matching device property is empty for a disabled device, so ask for the status instead.
    private static int ReadProblem(uint handle) =>
        NativeMethods.GetStatus(out var status, out var problem, handle, 0) == NativeMethods.Success
        && (status & NativeMethods.HasProblem) != 0
            ? (int)problem
            : 0;

    private static InstalledDriver? ReadDriver(uint handle, string? driverKey, string? className)
    {
        var versionText = Read(handle, PropertyKey.DriverVersion).AsString();
        if (driverKey is null && versionText is null)
        {
            return null;
        }

        return new InstalledDriver(
            DriverVersion.TryParse(versionText, out var version) ? version : null,
            Read(handle, PropertyKey.DriverProvider).AsString(),
            Read(handle, PropertyKey.DriverDate).AsDate())
        {
            PackageVersion = string.Equals(className, "Display", StringComparison.OrdinalIgnoreCase)
                ? PackageVersionFrom(ReadClassValue(driverKey, "RadeonSoftwareVersion"))
                : null,
        };
    }

    // Network drivers must record these standard values, which tell Wi-Fi from wired adapters.
    private static NetworkMedium ReadMedium(string? driverKey) =>
        MediumFrom(ReadClassValue(driverKey, "*IfType"), ReadClassValue(driverKey, "*PhysicalMediaType"));

    /// <summary>AMD records its own version, such as "26.12.1", next to the graphics driver.</summary>
    internal static DriverVersion? PackageVersionFrom(string? text) =>
        DriverVersion.TryParse(text?.Trim().Split(' ', '-')[0], out var version) ? version : null;

    // Drivers keep their settings in this part of the registry. Every user can read it.
    private static string? ReadClassValue(string? driverKey, string name)
    {
        if (driverKey is null)
        {
            return null;
        }

        try
        {
            using var key = Registry.LocalMachine.OpenSubKey($@"SYSTEM\CurrentControlSet\Control\Class\{driverKey}");
            return Convert.ToString(key?.GetValue(name), CultureInfo.InvariantCulture);
        }
        catch (Exception e) when (e is SecurityException or UnauthorizedAccessException or IOException)
        {
            return null;
        }
    }

    private static PropertyValue Read(uint handle, PropertyKey key)
    {
        var data = new byte[512];
        for (var attempt = 0; attempt < 5; attempt++)
        {
            var size = (uint)data.Length;
            var status = NativeMethods.GetProperty(handle, key, out var type, data, ref size, 0);
            if (status == NativeMethods.Success)
            {
                return new PropertyValue(type, data[..(int)size]);
            }

            if (status != NativeMethods.BufferTooSmall)
            {
                break;
            }

            data = new byte[size];
        }

        // Missing properties are normal: many devices have no driver date or product name.
        return new PropertyValue(0, []);
    }

    private static void Check(int status)
    {
        if (status != NativeMethods.Success)
        {
            throw new Win32Exception($"Windows could not list its devices (code 0x{status:X}).");
        }
    }
}
