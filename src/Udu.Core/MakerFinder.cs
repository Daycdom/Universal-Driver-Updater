using System.Text.RegularExpressions;

namespace Udu.Core;

/// <summary>Who made something. <paramref name="Known"/> is null when we have no official site for them.</summary>
/// <param name="Name">The name to show, or null when nothing identifies the maker.</param>
/// <param name="Known">The manufacturer, when its official sites are known.</param>
public sealed record Maker(string? Name, Manufacturer? Known)
{
    public static readonly Maker Unknown = new(null, null);

    internal static Maker From(Manufacturer known) => new(known.Name, known);
}

/// <summary>Works out who made the PC, a chip or a plug-in product.</summary>
public sealed partial class MakerFinder(ManufacturerList manufacturers)
{
    /// <summary>The maker of the PC, or of the motherboard in a custom-built PC.</summary>
    public Maker OfComputer(ComputerInfo computer)
    {
        ArgumentNullException.ThrowIfNull(computer);

        // A virtual machine has no maker that offers drivers. Microsoft's, for one, reports Microsoft as its maker.
        if (computer.Model?.Contains("Virtual Machine", StringComparison.OrdinalIgnoreCase) == true)
        {
            return Maker.Unknown;
        }

        var known = new[] { computer.Maker, computer.BoardMaker }
            .Select(manufacturers.ByName)
            .FirstOrDefault(maker => maker?.MakesComputers == true);
        return known is not null
            ? Maker.From(known)
            : new Maker(computer.BoardMaker ?? computer.Maker, null);
    }

    /// <summary>The maker of the processor, whose chipset package covers the processor too.</summary>
    public Maker? OfProcessor(ComputerInfo computer)
    {
        ArgumentNullException.ThrowIfNull(computer);

        return manufacturers.ByName(computer.Processor) is { } maker ? Maker.From(maker) : null;
    }

    /// <summary>True for the sound output of a graphics card. Its driver comes with the graphics driver.</summary>
    public static bool IsGraphicsAudio(Device device)
    {
        ArgumentNullException.ThrowIfNull(device);

        return device.HardwareIds.Any(id => id.StartsWith(@"HDAUDIO\", StringComparison.OrdinalIgnoreCase)
            && (id.Contains("VEN_1002", StringComparison.OrdinalIgnoreCase)
                || id.Contains("VEN_10DE", StringComparison.OrdinalIgnoreCase)));
    }

    /// <summary>The maker of the chip that a device is built around.</summary>
    public Maker OfChip(Device device)
    {
        ArgumentNullException.ThrowIfNull(device);

        return device.HardwareIds.Concat(device.CompatibleIds)
            .Select(FromId)
            .FirstOrDefault(maker => maker is not null) ?? FromDriver(device) ?? Maker.Unknown;
    }

    /// <summary>
    /// The maker of a separate card, such as a sound card. Null for parts built into the PC.
    /// </summary>
    public Maker? OfCard(Device device, ComputerInfo computer)
    {
        ArgumentNullException.ThrowIfNull(device);

        var code = device.HardwareIds.Select(id => CardId().Match(id)).FirstOrDefault(match => match.Success)?.Groups[1].Value;
        var maker = manufacturers.ByPci(code);

        // A chip maker's own code on a built-in chip is normal, and does not mean a separate card.
        return maker is null || maker.MakesChips || maker == OfComputer(computer).Known
            ? null
            : Maker.From(maker);
    }

    /// <summary>The brand of a plug-in product.</summary>
    public Maker OfProduct(PlugInProduct product)
    {
        ArgumentNullException.ThrowIfNull(product);

        // The brand in the name is best: a headset can report the code of the company that made its USB chip.
        if (manufacturers.ByName(product.Name) is { } named)
        {
            return Maker.From(named);
        }

        return UsbMaker(product.VendorCode)
            ?? product.Devices.SelectMany(d => d.HardwareIds).Select(FromId).FirstOrDefault(maker => maker is not null)
            ?? product.Devices.Select(FromDriver).FirstOrDefault(maker => maker is not null)
            ?? Maker.Unknown;
    }

    private Maker? FromDriver(Device device) => device.HasMakerDriver
        ? new Maker(device.Driver!.Provider, manufacturers.ByName(device.Driver.Provider)) is { Known: { } known }
            ? Maker.From(known)
            : new Maker(device.Driver.Provider, null)
        : null;

    private Maker? FromId(string id)
    {
        if (id.StartsWith("USB", StringComparison.OrdinalIgnoreCase) || id.StartsWith("HID", StringComparison.OrdinalIgnoreCase))
        {
            var usb = UsbId().Match(id);
            return usb.Success ? UsbMaker(usb.Groups[1].Value) : null;
        }

        if (id.StartsWith(@"MONITOR\", StringComparison.OrdinalIgnoreCase) && id.Length >= 11)
        {
            return manufacturers.ByMonitor(id.Substring(8, 3)) is { } monitor ? Maker.From(monitor) : null;
        }

        if (id.StartsWith(@"ACPI\", StringComparison.OrdinalIgnoreCase) || id.StartsWith('*'))
        {
            var acpi = AcpiId().Match(id);
            return manufacturers.ByAcpi(acpi.Groups[1].Value) is { } maker ? Maker.From(maker) : null;
        }

        // PCI, and HDAUDIO for the audio chip on a motherboard, both use the PCI list of makers.
        var pci = PciId().Match(id);
        if (!pci.Success)
        {
            return null;
        }

        var code = pci.Groups[1].Value;
        return manufacturers.ByPci(code) is { } chip
            ? Maker.From(chip)
            : IdNames.Pci.Vendor(code) is { } name ? new Maker(name, null) : null;
    }

    private Maker? UsbMaker(string? code) => manufacturers.ByUsb(code) is { } maker
        ? Maker.From(maker)
        : IdNames.Usb.Vendor(code) is { } name ? new Maker(name, null) : null;

    [GeneratedRegex(@"[\\&]VEN_([0-9A-F]{4})(?![0-9A-Z])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PciId();

    [GeneratedRegex(@"^PCI\\.*&SUBSYS_[0-9A-F]{4}([0-9A-F]{4})", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex CardId();

    [GeneratedRegex(@"[\\&]VID_([0-9A-F]{4})(?![0-9A-F])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex UsbId();

    [GeneratedRegex(@"^(?:ACPI\\(?:VEN_)?|\*)([A-Z][A-Z0-9]{3})", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex AcpiId();
}
