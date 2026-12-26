using System.Text.RegularExpressions;

namespace Udu.Core;

/// <summary>One line in the driver check: a built-in part or a plug-in product.</summary>
/// <param name="Name">The name to show.</param>
/// <param name="Type">The group it belongs to.</param>
/// <param name="Device">The entry whose driver stands for the part.</param>
/// <param name="Devices">All entries that belong to the part.</param>
/// <param name="Product">Set for a plug-in product.</param>
public sealed partial record PartToCheck(
    string Name, PartType Type, Device Device, IReadOnlyList<Device> Devices, PlugInProduct? Product)
{
    // Common parts that Windows calls only "Unknown device" until their driver is installed.
    private static readonly Dictionary<string, string> AcpiNames = new()
    {
        ["INTC1056"] = "Serial IO GPIO controller",
        ["INTC1078"] = "HID Event Filter",
    };

    /// <summary>True when Windows says that some of it does not work, although it has a driver.</summary>
    public bool HasProblem => Devices.Any(device => device.HasProblem);

    public bool IsMissingDriver => Devices.Any(device => device.IsMissingDriver);

    /// <summary>Lists what to check. Software and standard Windows entries are left out.</summary>
    public static IReadOnlyList<PartToCheck> From(HardwareScan scan)
    {
        ArgumentNullException.ThrowIfNull(scan);

        var products = PlugInProduct.Find(scan.Devices);
        var inProducts = products.SelectMany(product => product.Devices).ToHashSet(ReferenceEqualityComparer.Instance);
        var builtIn = scan.Devices
            .Where(device => !inProducts.Contains(device) && PartClassifier.Classify(device) != PartType.WindowsComponent)
            .ToList();

        // A chipset has dozens of entries, but one package from the manufacturer covers them all.
        // One that does not work gets its own line, because the rest, such as the processor, is fine.
        var chipset = builtIn
            .Where(d => PartClassifier.Classify(d) == PartType.ProcessorAndChipset && !d.IsMissingDriver && !d.HasProblem)
            .ToList();
        var parts = new List<PartToCheck>();
        if (chipset.Count > 0)
        {

            // The commonest maker's driver is the chipset driver. A graphics card can add one of its own here.
            var main = chipset.Where(d => d.HasMakerDriver)
                .GroupBy(d => d.Driver!.Provider, StringComparer.OrdinalIgnoreCase)
                .MaxBy(group => group.Count())?.First() ?? chipset[0];
            var name = scan.Computer.Processor is { } processor ? $"{processor} and chipset" : "Processor and chipset";
            parts.Add(new PartToCheck(name, PartType.ProcessorAndChipset, main, chipset, null));
        }

        // Identical parts, such as two equal drives, need only one line.
        parts.AddRange(builtIn.Except(chipset, ReferenceEqualityComparer.Instance).Cast<Device>()
            .GroupBy(d => (NameOf(d), PartClassifier.Classify(d), d.Driver, d.HardwareIds.Count > 0 ? d.HardwareIds[0] : null))
            .Select(group => new PartToCheck(group.Key.Item1, group.Key.Item2, group.First(), [.. group], null)));

        parts.AddRange(products.Select(product => new PartToCheck(
            product.Name,
            product.Kinds.Count > 0 ? product.Kinds[0] : PartType.Other,
            MainDevice(product),
            product.Devices,
            product)));
        return parts;
    }

    // A product can have several drivers, such as a printer's and its fax's. The one for its main function counts.
    private static Device MainDevice(PlugInProduct product)
    {
        var kind = product.Kinds.Count > 0 ? product.Kinds[0] : PartType.Other;
        return product.Devices
            .OrderByDescending(d => d.IsMissingDriver)
            .ThenByDescending(d => d.HasProblem)
            .ThenByDescending(d => d.HasMakerDriver && PartClassifier.Classify(d) != PartType.WindowsComponent)
            .ThenByDescending(d => PartClassifier.Classify(d) == kind)
            .ThenBy(d => d.Name.Contains("fax", StringComparison.OrdinalIgnoreCase))
            .ThenByDescending(d => d.HasMakerDriver)
            .First();
    }

    // Without a driver, Windows knows only "Unknown device" or a vague name, while the public ID list may know more.
    private static string NameOf(Device device)
    {
        if (!device.IsMissingDriver)
        {
            return device.Name;
        }

        foreach (var match in device.HardwareIds.Select(id => PciDevice().Match(id)).Where(match => match.Success))
        {
            var vendor = IdNames.Pci.Vendor(match.Groups[1].Value);
            if (vendor is not null)
            {
                return $"{vendor} {IdNames.Pci.Device(match.Groups[1].Value, match.Groups[2].Value) ?? device.Name}";
            }
        }

        // The part's own code, such as INTC1056, is what other people name when they write about it.
        foreach (var match in device.HardwareIds.Select(id => AcpiDevice().Match(id)).Where(match => match.Success))
        {
            var (vendor, code) = (match.Groups[1].Value.ToUpperInvariant(), match.Groups[2].Value.ToUpperInvariant());
            if (ManufacturerList.Default.ByAcpi(vendor) is { } maker)
            {
                return AcpiNames.GetValueOrDefault(vendor + code) is { } known
                    ? $"{maker.Name} {known} ({vendor}{code})"
                    : $"{maker.Name} device ({vendor}{code})";
            }
        }

        return device.HardwareIds.Count > 0 ? $"{device.Name} ({device.HardwareIds[0]})" : device.Name;
    }

    [GeneratedRegex(@"^ACPI\\(?:VEN_)?([A-Z]{4})(?:&DEV_)?([0-9A-F]{4})$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex AcpiDevice();

    [GeneratedRegex(@"^PCI\\VEN_([0-9A-F]{4})&DEV_([0-9A-F]{4})", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PciDevice();
}
