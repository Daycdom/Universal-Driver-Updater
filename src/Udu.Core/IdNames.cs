using System.Globalization;
using System.IO.Compression;
using System.Text;

namespace Udu.Core;

/// <summary>Turns the codes in PCI and USB hardware IDs into names.</summary>
public sealed class IdNames
{
    private readonly Dictionary<int, string> _vendors = [];
    private readonly Dictionary<(int Vendor, int Device), string> _devices = [];

    private IdNames()
    {
    }

    private static readonly Lazy<IdNames> LazyPci = new(() => Load("pci.ids.gz"));
    private static readonly Lazy<IdNames> LazyUsb = new(() => Load("usb.ids.gz"));

    public static IdNames Pci => LazyPci.Value;

    public static IdNames Usb => LazyUsb.Value;

    /// <summary>Returns null for a code that is not in the list.</summary>
    public string? Vendor(string? vendorCode) =>
        TryCode(vendorCode, out var vendor) ? _vendors.GetValueOrDefault(vendor) : null;

    /// <summary>Returns null for a code that is not in the list.</summary>
    public string? Device(string? vendorCode, string? deviceCode) =>
        TryCode(vendorCode, out var vendor) && TryCode(deviceCode, out var device)
            ? _devices.GetValueOrDefault((vendor, device))
            : null;

    private static bool TryCode(string? text, out int code)
    {
        code = 0;
        return text?.Length == 4
            && int.TryParse(text, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out code);
    }

    private static IdNames Load(string resource)
    {
        using var stream = typeof(IdNames).Assembly.GetManifestResourceStream(resource)
            ?? throw new InvalidOperationException($"{resource} is missing from the program.");
        using var reader = new StreamReader(new GZipStream(stream, CompressionMode.Decompress), Encoding.UTF8);
        var names = new IdNames();
        names.Read(reader);
        return names;
    }

    // A vendor line is "8086  Intel Corporation". Its devices follow, each after one tab. Lines after two tabs
    // describe subsystems. Further down, other lists start with a letter, such as "C 03  Display controller".
    private void Read(TextReader reader)
    {
        int? vendor = null;
        while (reader.ReadLine() is { } line)
        {
            if (line.Length == 0 || line[0] == '#')
            {
                continue;
            }

            var isDevice = line[0] == '\t';
            var text = isDevice ? line[1..] : line;
            var isEntry = text.Length > 6 && text[4] == ' ' && text[5] == ' ' && TryCode(text[..4], out _);
            if (!isEntry)
            {
                vendor = isDevice ? vendor : null;
                continue;
            }

            TryCode(text[..4], out var code);
            var name = text[6..].Trim();
            if (!isDevice)
            {
                vendor = code;
                _vendors.TryAdd(code, name);
            }
            else if (vendor is { } owner)
            {
                _devices.TryAdd((owner, code), name);
            }
        }
    }
}
