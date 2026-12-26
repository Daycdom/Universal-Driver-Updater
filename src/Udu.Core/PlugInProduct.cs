using System.Text.RegularExpressions;

namespace Udu.Core;

/// <summary>
/// One product the user plugged in or paired. Windows splits a single headset or gaming mouse into
/// several entries, and this puts them back together.
/// </summary>
public sealed partial record PlugInProduct(string Name, IReadOnlyList<Device> Devices)
{
    private static readonly PartType[] KindOrder =
    [
        PartType.Printer, PartType.Camera, PartType.Audio, PartType.Mouse, PartType.Keyboard, PartType.Monitor,
        PartType.WiFi, PartType.WiredInternet, PartType.Bluetooth, PartType.Storage, PartType.Graphics,
        PartType.CardReader, PartType.Fingerprint, PartType.OtherInput, PartType.Usb, PartType.Other,
    ];

    /// <summary>What the product does, most telling first. A gaming mouse often also reports a keyboard.</summary>
    public IReadOnlyList<PartType> Kinds { get; } =
        [.. KindOrder.Intersect(Devices.Select(PartClassifier.Classify))];

    /// <summary>The USB maker code, such as 046D. Null when there is none.</summary>
    public string? VendorCode { get; } = UsbCode(Devices, "vendor");

    /// <summary>The USB product code. Null when there is none.</summary>
    public string? ProductCode { get; } = UsbCode(Devices, "product");

    public static IReadOnlyList<PlugInProduct> Find(IEnumerable<Device> devices)
    {
        ArgumentNullException.ThrowIfNull(devices);

        return
        [
            .. devices
                .Where(device => device.ProductId is not null)
                .GroupBy(device => device.ProductId)
                .Select(group => group.ToList())
                .Where(group => group.Exists(d => PartClassifier.Classify(d) != PartType.WindowsComponent))
                .Select(group => new PlugInProduct(BestName(group), group))
                .OrderBy(product => product.Name, StringComparer.OrdinalIgnoreCase),
        ];
    }

    private static string BestName(List<Device> devices)
    {
        // Prefer real hardware over software entries, and the product itself over one of its functions (MI_).
        var ordered = devices.OrderBy(d => PartClassifier.Classify(d) == PartType.WindowsComponent)
            .ThenBy(d => d.InstanceId.Contains("&MI_", StringComparison.OrdinalIgnoreCase))
            .ToList();

        return ordered.Select(d => d.ProductName).FirstOrDefault(name => !string.IsNullOrWhiteSpace(name))
            ?? ordered.OrderBy(d => PartClassifier.Classify(d) == PartType.WindowsComponent)
                .ThenBy(d => IsGeneric(d.Name)).First().Name;
    }

    private static bool IsGeneric(string name) =>
        name.StartsWith("USB ", StringComparison.OrdinalIgnoreCase)
        || name.StartsWith("HID", StringComparison.OrdinalIgnoreCase)
        || name.StartsWith("Generic", StringComparison.OrdinalIgnoreCase);

    private static string? UsbCode(IReadOnlyList<Device> devices, string part) => devices
        .SelectMany(device => device.HardwareIds)
        .Select(id => UsbId().Match(id))
        .Where(match => match.Success)
        .Select(match => match.Groups[part].Value.ToUpperInvariant())
        .FirstOrDefault();

    // Bluetooth writes VID&0002046D, where 0002 says that the code comes from the USB list.
    [GeneratedRegex(
        @"VID(?:_|&0002)(?<vendor>[0-9A-F]{4})[&_]PID[_&](?<product>[0-9A-F]{4})",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex UsbId();
}
