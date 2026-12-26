using System.Globalization;
using Udu.Core;

namespace Udu.Cli;

/// <summary>Prints a scan, grouped the way a user thinks about their PC.</summary>
internal static class ScanReport
{
    private static readonly PartType[] Order =
    [
        PartType.ProcessorAndChipset, PartType.Graphics, PartType.WiredInternet, PartType.WiFi, PartType.Bluetooth,
        PartType.Audio, PartType.Usb, PartType.Storage, PartType.CardReader, PartType.Camera, PartType.Fingerprint,
        PartType.Mouse, PartType.Keyboard, PartType.OtherInput, PartType.Monitor, PartType.Printer, PartType.Other,
    ];

    public static void Write(TextWriter output, HardwareScan scan, bool all)
    {
        WriteComputer(output, scan.Computer);

        var products = PlugInProduct.Find(scan.Devices);
        var inProducts = products.SelectMany(product => product.Devices).ToHashSet(ReferenceEqualityComparer.Instance);
        var parts = scan.Devices
            .Where(device => !inProducts.Contains(device))
            .ToLookup(PartClassifier.Classify);

        foreach (var type in Order)
        {
            WriteDevices(output, Label(type), parts[type]);
        }

        WriteProducts(output, products, all);

        if (all)
        {
            WriteDevices(output, "Software and standard Windows entries", parts[PartType.WindowsComponent]);
        }

        output.WriteLine();
        output.WriteLine($"{scan.Devices.Count} entries found.");
        var hidden = parts[PartType.WindowsComponent].Count();
        if (!all && hidden > 0)
        {
            output.WriteLine($"{hidden} software and standard Windows entries are not shown. Add --all to see them.");
        }

        if (all)
        {
            output.WriteLine("This list can show personal names. To share a scan, use the file from --save.");
        }

        var missing = scan.Devices.Count(device => device.IsMissingDriver);
        if (missing > 0)
        {
            output.WriteLine($"{missing} without a driver.");
        }
    }

    internal static string Label(PartType type) => type switch
    {
        PartType.ProcessorAndChipset => "Processor and chipset",
        PartType.WiredInternet => "Wired internet",
        PartType.WiFi => "Wi-Fi",
        PartType.Usb => "USB",
        PartType.Camera => "Camera or scanner",
        PartType.CardReader => "Card reader",
        PartType.Fingerprint => "Fingerprint reader",
        PartType.OtherInput => "Other input",
        PartType.WindowsComponent => "Windows",
        _ => type.ToString(),
    };

    private static void WriteComputer(TextWriter output, ComputerInfo computer)
    {
        Line("PC", Join(computer.Maker, computer.Model));
        Line("Motherboard", Join(computer.BoardMaker, computer.BoardModel));
        Line("Processor", computer.Processor);
        Line("Windows", Join(computer.WindowsVersion, computer.Architecture));

        void Line(string label, string? value) =>
            output.WriteLine($"{label + ":",-13}{(string.IsNullOrWhiteSpace(value) ? "Unknown" : DisplayText.Clean(value))}");

        static string Join(string? first, string? second) => $"{first} {second}".Trim();
    }

    private static void WriteDevices(TextWriter output, string heading, IEnumerable<Device> devices)
    {
        // A processor has one identical entry per thread, so equal lines are shown once with a count.
        var lines = devices.GroupBy(Describe)
            .OrderBy(group => group.Key, StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (lines.Count == 0)
        {
            return;
        }

        output.WriteLine();
        output.WriteLine(heading);
        foreach (var line in lines)
        {
            output.WriteLine(line.Count() > 1 ? $"  {line.Key} (x{line.Count()})" : $"  {line.Key}");
        }
    }

    private static void WriteProducts(TextWriter output, IReadOnlyList<PlugInProduct> products, bool all)
    {
        if (products.Count == 0)
        {
            return;
        }

        output.WriteLine();
        output.WriteLine("Plug-in devices");
        foreach (var product in products)
        {
            var kinds = string.Join(", ", product.Kinds.Select(Label));
            var code = product.VendorCode is null ? "" : $" [{product.VendorCode}:{product.ProductCode}]";
            output.WriteLine($"  {DisplayText.Clean(product.Name)} ({kinds}){code}");
            foreach (var device in product.Devices.Where(d => all || d.ProblemCode != 0 || d.HasMakerDriver))
            {
                output.WriteLine($"    {Describe(device)}");
            }
        }
    }

    private static string Describe(Device device)
    {
        var name = DisplayText.Clean(device.Name);
        var productName = DisplayText.Clean(device.ProductName);
        if (device.ProductId is null && productName.Length > 0 && name.StartsWith("USB ", StringComparison.OrdinalIgnoreCase))
        {
            // For a part soldered to the motherboard, "USB Input Device" alone says nothing.
            name = $"{productName} ({name})";
        }

        if (device.IsMissingDriver)
        {
            var id = DisplayText.Clean(device.HardwareIds.Count > 0 ? device.HardwareIds[0] : "no hardware ID");
            return $"{name}: NO DRIVER ({id})";
        }

        if (device.Driver is not { } driver)
        {
            return $"{name}: no driver needed";
        }

        // Intel dates its chipset drivers 1968 on purpose, so that Windows prefers newer drivers.
        var date = driver.Date?.Year < 1990 ? null : driver.Date?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var details = new[] { driver.Version?.ToString() ?? "unknown version", driver.Provider, date }
            .Where(part => !string.IsNullOrWhiteSpace(part));
        var problem = device.ProblemCode switch
        {
            0 => "",
            Device.Disabled => " (disabled)",
            var code => $" (Device Manager problem {code.ToString(CultureInfo.InvariantCulture)})",
        };
        return $"{name}: {DisplayText.Clean(string.Join(", ", details))}{problem}";
    }
}
