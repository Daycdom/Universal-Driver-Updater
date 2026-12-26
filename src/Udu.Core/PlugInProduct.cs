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
    public IReadOnlyList<PartType> Kinds { get; } = FindKinds(Name, Devices);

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
                .Where(device => device.ProductId is not null || IsOnNetwork(device))
                .GroupBy(device => device.ProductId is { } id ? (object)id : device)
                .Select(group => group.ToList())
                .Where(group => group.Exists(d => PartClassifier.Classify(d) != PartType.WindowsComponent))
                .Select(group => new PlugInProduct(NameOf(group), group))
                .OrderBy(product => product.Name, StringComparer.OrdinalIgnoreCase),
        ];
    }

    /// <summary>The name to look for on the brand's site.</summary>
    public string SearchName
    {
        get
        {
            var name = NetworkSuffix().Replace(Name, "");
            if (IsGeneric(name))
            {
                return SourceAnswer.ModelOnLabel;
            }

            // Many screens call themselves only "BenQ LCD", and TVs use the name of their input, such as "LG TV SSCR2".
            return Kinds is [PartType.Monitor, ..]
                && (ScreenWord().IsMatch(name) || !name.Any(char.IsAsciiDigit))
                    ? SourceAnswer.ModelOnLabel
                    : name;
        }
    }

    // A network printer or scanner is not plugged in, but it is a product of its own brand all the same.
    private static bool IsOnNetwork(Device device) =>
        device.Bus is "SWD" or "ROOT" && PartClassifier.Classify(device) is PartType.Printer or PartType.Camera;

    private static List<PartType> FindKinds(string name, IReadOnlyList<Device> devices)
    {
        var kinds = KindOrder.Intersect(devices.Select(PartClassifier.Classify)).ToList();
        var mouse = kinds.IndexOf(PartType.Mouse);
        var keyboard = kinds.IndexOf(PartType.Keyboard);
        if (mouse >= 0 && keyboard >= 0 && IsMainlyKeyboard(name, devices))
        {
            (kinds[mouse], kinds[keyboard]) = (kinds[keyboard], kinds[mouse]);
        }

        return kinds;
    }

    // Gaming mice also report a keyboard, and the reverse. Products normally list their main function first.
    private static bool IsMainlyKeyboard(string name, IReadOnlyList<Device> devices)
    {
        if (name.Contains("mouse", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return name.Contains("keyboard", StringComparison.OrdinalIgnoreCase)
            || string.CompareOrdinal(First(PartType.Keyboard), First(PartType.Mouse)) < 0;

        string? First(PartType type) => devices
            .Where(device => PartClassifier.Classify(device) == type)
            .Select(device => FunctionNumber().Match(device.InstanceId).Value.ToUpperInvariant())
            .Min(StringComparer.Ordinal);
    }

    private static string NameOf(List<Device> devices)
    {
        var name = ScreenName().Replace(BestName(devices), "$1");

        // "HID Device" could be anything, so say at least who made it.
        return name.StartsWith("HID", StringComparison.OrdinalIgnoreCase)
            && IdNames.Usb.Vendor(UsbCode(devices, "vendor")) is { } vendor
                ? $"{name} from {vendor}"
                : name;
    }

    private static string BestName(List<Device> devices)
    {
        // For Bluetooth, this entry has the name that the user sees when pairing.
        var paired = devices.Find(d =>
            d.InstanceId.StartsWith(@"BTHENUM\DEV_", StringComparison.OrdinalIgnoreCase)
            || d.InstanceId.StartsWith(@"BTHLE\DEV_", StringComparison.OrdinalIgnoreCase));
        if (paired is not null)
        {
            return paired.Name;
        }

        // Prefer real hardware over software entries, and the product itself over one of its functions (MI_).
        var ordered = devices.OrderBy(d => PartClassifier.Classify(d) == PartType.WindowsComponent)
            .ThenBy(d => d.InstanceId.Contains("&MI_", StringComparison.OrdinalIgnoreCase))
            .ToList();
        var productName = ordered.Select(d => d.ProductName).FirstOrDefault(name => !string.IsNullOrWhiteSpace(name));
        if (productName is not null && !IsGeneric(productName))
        {
            return productName;
        }

        // A wireless receiver often calls itself only "USB Receiver", while the maker's driver knows the product.
        var fromMaker = ordered
            .Where(d => d.HasMakerDriver && !IsGeneric(d.Name))
            .Select(d => d.Name)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        return fromMaker.Count == 1
            ? fromMaker[0]
            : productName ?? ordered.Find(d => !IsGeneric(d.Name))?.Name ?? ordered[0].Name;
    }

    private static bool IsGeneric(string name) =>
        name.StartsWith("USB ", StringComparison.OrdinalIgnoreCase)
        || name.StartsWith("HID", StringComparison.OrdinalIgnoreCase)
        || name.StartsWith("Generic", StringComparison.OrdinalIgnoreCase)
        || name.EndsWith("Wireless Receiver", StringComparison.OrdinalIgnoreCase);

    private static string? UsbCode(IReadOnlyList<Device> devices, string part) => devices
        .SelectMany(device => device.HardwareIds)
        .Select(id => UsbId().Match(id))
        .Where(match => match.Success)
        .Select(match => match.Groups[part].Value.ToUpperInvariant())
        .FirstOrDefault();

    // Windows adds "Generic Monitor" to the name of a screen that uses its standard driver.
    [GeneratedRegex(@"^Generic .*Monitor \((.+)\)$", RegexOptions.CultureInvariant)]
    private static partial Regex ScreenName();

    [GeneratedRegex(@"\b(?:TV|LCD)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ScreenWord();

    [GeneratedRegex(@"\s*\((?:NET|Network)\)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex NetworkSuffix();

    [GeneratedRegex(@"MI_[0-9A-F]{2}(?:&COL[0-9A-F]{2})?", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex FunctionNumber();

    // Bluetooth writes VID&0002046D, where 0002 says that the code comes from the USB list.
    [GeneratedRegex(
        @"VID(?:_|&0002)(?<vendor>[0-9A-F]{4})[&_]PID[_&](?<product>[0-9A-F]{4})",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex UsbId();
}
