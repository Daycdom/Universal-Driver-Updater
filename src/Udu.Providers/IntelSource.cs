using System.Globalization;
using System.Text.RegularExpressions;
using Udu.Core;

namespace Udu.Providers;

/// <summary>
/// Points to Intel's download page for the one driver that a part needs. Intel's site turns programs away, so this
/// does not connect to it.
/// </summary>
public sealed partial class IntelSource : IDriverSource
{
    private const string Downloads = "https://www.intel.com/content/www/us/en/download/";
    private static readonly Driver Arc = new("785597/intel-arc-graphics-windows.html");
    private static readonly Driver Gen11To14 = new("864990/intel-11th-14th-gen-processor-graphics-windows.html");
    private static readonly Driver Gen7To10 = new("776137/intel-7th-10th-gen-processor-graphics-windows.html");

    // Intel ended updates for these on 15 June 2024, and says so on both pages.
    private static readonly Driver Gen6 = new("18799/intel-graphics-driver-for-windows-15-45.html", IsFinal: true);
    private static readonly Driver Gen4To5 = new("18369/intel-graphics-driver-for-windows-15-40.html", IsFinal: true);

    // Read on 2026-12-26. Each page always offers the newest version.
    private static readonly Driver WiFi = new(
        "19351/intel-wireless-wi-fi-drivers-for-windows-10-and-windows-11.html", Name: "Intel Wireless Wi-Fi Drivers");
    private static readonly Driver Bluetooth = new(
        "18649/intel-wireless-bluetooth-drivers-for-windows-10-and-windows-11.html", Name: "Intel Wireless Bluetooth Drivers");
    private static readonly Driver Wired11 = new(
        "727998/intel-network-adapter-driver-for-microsoft-windows-11.html", Name: "Intel Network Adapter Driver for Windows 11");
    private static readonly Driver Wired10 = new(
        "18293/intel-network-adapter-driver-for-windows-10.html", Name: "Intel Network Adapter Driver for Windows 10");
    private static readonly Driver Chipset = new("19347/chipset-inf-utility.html", Name: "Chipset INF Utility");

    // Bluetooth in wireless cards that the current package leaves out: 7260, 7265, 8260 and 8265, 3168, and AX200.
    private static readonly string[] OlderBluetooth = ["07DC", "0A2A", "0A2B", "0AA7", "0029"];

    /// <summary>Every page this can point to, for the link test.</summary>
    public static IReadOnlyList<string> Pages { get; } =
        [.. new[] { Arc, Gen11To14, Gen7To10, Gen6, Gen4To5, WiFi, Bluetooth, Wired11, Wired10, Chipset }.Select(driver => Downloads + driver.Path)];

    public Task<SourceAnswer> AskAsync(DriverQuestion question, CancellationToken cancellation)
    {
        ArgumentNullException.ThrowIfNull(question);

        var (maker, _, part, computer) = question;
        var driver = part.Type switch
        {
            PartType.Graphics => Find(part.Name, computer.Processor),
            PartType.WiFi when CurrentWiFi().IsMatch(part.Name) => WiFi,
            PartType.Bluetooth when !part.Devices.SelectMany(device => device.HardwareIds).Any(IsOlderBluetooth) => Bluetooth,
            PartType.WiredInternet => WiredFor(part.Name, computer),

            // The package names the chipset's parts. It does not bring a missing driver or repair a part.
            PartType.ProcessorAndChipset when !part.IsMissingDriver && !part.HasProblem => Chipset,
            _ => null,
        };
        return Task.FromResult<SourceAnswer>(
            driver is not null && HttpsLink.TryCreate(Downloads + driver.Path, out var page)
                ? new SourceAnswer.ProductPage(maker.Name, page, driver.IsFinal, Name: driver.Name)
                : new SourceAnswer.ProductPage(maker.Name, maker.PageFor(part.Type), LookFor: part.Name));
    }

    private static bool IsOlderBluetooth(string id) =>
        OlderBluetooth.Any(code => id.Contains($"VID_8087&PID_{code}", StringComparison.OrdinalIgnoreCase));

    private static Driver? WiredFor(string name, ComputerInfo computer)
    {
        if (!CurrentWired().IsMatch(name) || !Version.TryParse(computer.WindowsVersion, out var windows) || windows.Major != 10)
        {
            return null;
        }

        // The page for Windows 10 does not list the I219.
        return windows.Build >= 22000 ? Wired11 : name.Contains("I219", StringComparison.OrdinalIgnoreCase) ? null : Wired10;
    }

    // Returns null when unsure. The general download page is better than the wrong driver.
    private static Driver? Find(string graphics, string? processor)
    {
        var name = Marks().Replace(graphics, " ");
        if (ArcName().IsMatch(name))
        {
            return Arc;
        }

        if (IrisXe().IsMatch(name))
        {
            return Gen11To14;
        }

        if (IrisPlus().IsMatch(name))
        {
            return Gen7To10;
        }

        if (Model().Match(name) is { Success: true } model)
        {
            return model.Groups[1].Value switch
            {
                "710" or "730" or "750" or "770" => Gen11To14,
                "600" or "605" or "610" or "615" or "617" or "620" or "630" => Gen7To10,
                "510" or "515" or "520" or "530" or "540" or "550" or "580" => Gen6,
                "4200" or "4400" or "4600" or "5000" or "5100" or "5200" or "5300" or "5500" or "5600" or "6000"
                    or "6100" or "6200" => Gen4To5,
                _ => null,
            };
        }

        // Many laptops report only "Intel(R) UHD Graphics" or "Intel(R) Graphics", so go by the processor.
        return NoModel().IsMatch(name) ? ForProcessor(processor) : null;
    }

    private static Driver? ForProcessor(string? processor)
    {
        var name = Marks().Replace(processor ?? "", " ");
        if (CoreUltra().IsMatch(name))
        {
            return Arc;
        }

        var match = CoreNumber().Match(name);
        if (!match.Success)
        {
            return null;
        }

        // i7-8550U is 8th generation, i5-1135G7 is 11th and i5-13600KF is 13th.
        var number = match.Groups[1].Value;
        var digits = number.Length == 5 || number[0] == '1' ? 2 : 1;
        return int.Parse(number[..digits], CultureInfo.InvariantCulture) switch
        {
            >= 11 and <= 14 => Gen11To14,
            >= 7 and <= 10 => Gen7To10,
            6 => Gen6,
            4 or 5 => Gen4To5,
            _ => null,
        };
    }

    private sealed record Driver(string Path, bool IsFinal = false, string? Name = null);

    // The models that Intel lists for the current packages. Older ones need an older package.
    [GeneratedRegex(@"\b(?:BE2\d\d|AX(?:101|201|203|210|211|221|231|411)|9260|946[012]|9560)(?:NGW|D2W)?\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex CurrentWiFi();

    [GeneratedRegex(@"\b(?:I210|I219|I225|I226|I350|X550|X710|XL710|XXV710|E610|E810)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex CurrentWired();

    [GeneratedRegex(@"\((?:R|TM)\)|[®™\s]+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Marks();

    [GeneratedRegex(@"\bArc\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ArcName();

    [GeneratedRegex(@"\bIris\s+Xe\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex IrisXe();

    [GeneratedRegex(@"\bIris\s+Plus\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex IrisPlus();

    [GeneratedRegex(@"\b(?:HD|UHD|Iris|Iris\s+Pro)\s+Graphics\s+P?(\d{3,4})\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Model();

    [GeneratedRegex(@"^\s*Intel\s+(?:U?HD\s+)?Graphics(?:\s+Family)?\s*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex NoModel();

    [GeneratedRegex(@"\bCore\s+Ultra\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex CoreUltra();

    [GeneratedRegex(@"\bi[3579]-(\d{4,5})(?!\d)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex CoreNumber();
}
