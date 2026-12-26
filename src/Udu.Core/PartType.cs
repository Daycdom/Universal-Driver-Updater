namespace Udu.Core;

/// <summary>The groups a user sees.</summary>
public enum PartType
{
    /// <summary>Hardware that fits no other group. Always shown, so that nothing is lost.</summary>
    Other = 0,
    ProcessorAndChipset,
    Graphics,
    WiredInternet,
    WiFi,
    Bluetooth,
    Audio,
    Usb,
    Storage,
    CardReader,

    /// <summary>Cameras and scanners, which older drivers put in the same Windows class.</summary>
    Camera,
    Fingerprint,
    Mouse,
    Keyboard,
    OtherInput,
    Monitor,
    Printer,

    /// <summary>Software and standard Windows entries that are not separate hardware.</summary>
    WindowsComponent,
}

/// <summary>Works out which group a device belongs to.</summary>
public static class PartClassifier
{
    // Entries on these buses are created by Windows or by programs, not by hardware.
    private static readonly HashSet<string> SoftwareBuses = ["SWD", "ROOT", "HTREE", "SW", "SWC", "STORAGE", "UMB"];

    public static PartType Classify(Device device)
    {
        ArgumentNullException.ThrowIfNull(device);

        // Windows entries are normally hidden, and a device without a driver must never be.
        var type = Group(device);
        return type == PartType.WindowsComponent && device.IsMissingDriver ? PartType.Other : type;
    }

    private static PartType Group(Device device)
    {
        var type = FromClass(device);

        // A network printer or scanner exists only as a software entry, so it must be kept. Windows'
        // own "Print to PDF" and similar entries are not printers.
        if (type is PartType.Printer or PartType.Camera && device.Bus is ("SWD" or "ROOT"))
        {
            return string.Equals(device.Driver?.Provider, "Microsoft", StringComparison.OrdinalIgnoreCase)
                ? PartType.WindowsComponent
                : type.Value;
        }

        if (device.IsVirtual
            || SoftwareBuses.Contains(device.Bus)
            || device.Bus.StartsWith('{') // Windows names its own software buses with a GUID.
            || IsWindowsBluetooth(device))
        {
            return PartType.WindowsComponent;
        }

        return type ?? FromIds(device) ?? PartType.Other;
    }

    private static PartType? FromClass(Device device) => device.ClassName?.ToUpperInvariant() switch
    {
        "PROCESSOR" or "COMPUTEACCELERATOR" => PartType.ProcessorAndChipset,
        "SYSTEM" => IsStandardAcpi(device) ? PartType.WindowsComponent : PartType.ProcessorAndChipset,
        "DISPLAY" => PartType.Graphics,
        "NET" => FromNetwork(device),
        "BLUETOOTH" => PartType.Bluetooth,
        "MEDIA" => PartType.Audio,
        "USB" => PartType.Usb,
        "HDC" or "SCSIADAPTER" or "DISKDRIVE" or "CDROM" => PartType.Storage,
        "SDHOST" or "MTD" or "SMARTCARDREADER" => PartType.CardReader,
        "CAMERA" or "IMAGE" => PartType.Camera,
        "BIOMETRIC" => PartType.Fingerprint,
        "MOUSE" => PartType.Mouse,
        "KEYBOARD" => PartType.Keyboard,
        "HIDCLASS" => PartType.OtherInput,
        "MONITOR" => PartType.Monitor,
        "PRINTER" or "PRINTQUEUE" => PartType.Printer,
        "AUDIOENDPOINT" or "SOFTWARECOMPONENT" or "SOFTWAREDEVICE" or "VOLUME" or "VOLUMESNAPSHOT" or "COMPUTER"
            => PartType.WindowsComponent,
        _ => null,
    };

    private static PartType? FromNetwork(Device device) => device.Medium switch
    {
        NetworkMedium.WiFi => PartType.WiFi,
        NetworkMedium.Wired => PartType.WiredInternet,
        NetworkMedium.Bluetooth => PartType.Bluetooth,
        _ => FromIds(device) ?? PartType.WiredInternet,
    };

    /// <summary>
    /// Uses the standard PCI and USB class codes, which are present even when no driver is installed.
    /// </summary>
    private static PartType? FromIds(Device device)
    {
        foreach (var id in device.HardwareIds.Concat(device.CompatibleIds))
        {
            var type = FromPciClass(CodeAfter(id, "&CC_", 4)) ?? FromUsbClass(id);
            if (type is not null)
            {
                return type;
            }
        }

        return null;
    }

    private static PartType? FromPciClass(string? code) => code switch
    {
        null => null,
        "0280" => PartType.WiFi,
        "0D11" => PartType.Bluetooth,
        "0C03" => PartType.Usb,
        "0C05" => PartType.ProcessorAndChipset,
        "0805" => PartType.CardReader,
        "0480" => PartType.Audio,
        _ => code[..2] switch
        {
            "01" => PartType.Storage,
            "02" => PartType.WiredInternet,
            "03" => PartType.Graphics,
            "04" => code is "0401" or "0403" ? PartType.Audio : null,
            "05" or "06" or "07" or "08" or "10" or "11" or "12" => PartType.ProcessorAndChipset,
            _ => null,
        },
    };

    private static PartType? FromUsbClass(string id)
    {
        if (id.StartsWith(@"USB\Class_E0&SubClass_01&Prot_01", StringComparison.OrdinalIgnoreCase))
        {
            return PartType.Bluetooth;
        }

        return id.StartsWith(@"USB\", StringComparison.OrdinalIgnoreCase)
            ? CodeAfter(id, @"\Class_", 2) switch
            {
                "01" => PartType.Audio,
                "03" => PartType.OtherInput,
                "06" or "0E" => PartType.Camera,
                "07" => PartType.Printer,
                "08" => PartType.Storage,
                "09" => PartType.Usb,
                "0B" => PartType.CardReader,
                _ => null,
            }
            : null;
    }

    private static string? CodeAfter(string id, string marker, int length)
    {
        var start = id.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
        return start >= 0 && id.Length >= start + marker.Length + length
            ? id.Substring(start + marker.Length, length).ToUpperInvariant()
            : null;
    }

    // Windows adds these below every Bluetooth adapter. A saved scan keeps this only in the hardware IDs.
    private static bool IsWindowsBluetooth(Device device) =>
        device.HardwareIds.Any(id => id.StartsWith(@"BTH\MS_", StringComparison.OrdinalIgnoreCase));

    // These IDs are for generic parts such as timers, which always use Windows' own driver.
    private static bool IsStandardAcpi(Device device) =>
        device.InstanceId.StartsWith(@"ACPI\ACPI", StringComparison.OrdinalIgnoreCase)
        || device.InstanceId.StartsWith(@"ACPI\PNP", StringComparison.OrdinalIgnoreCase)
        || device.InstanceId.StartsWith(@"ACPI\FIXEDBUTTON", StringComparison.OrdinalIgnoreCase)
        || device.InstanceId.StartsWith(@"ACPI\THERMALZONE", StringComparison.OrdinalIgnoreCase)
        || device.InstanceId.StartsWith(@"ACPI_HAL\", StringComparison.OrdinalIgnoreCase);
}
