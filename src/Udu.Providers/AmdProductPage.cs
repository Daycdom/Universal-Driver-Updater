using System.Net;
using System.Text.RegularExpressions;
using Udu.Core;

namespace Udu.Providers;

/// <summary>What AMD offers for one version of Windows.</summary>
/// <param name="Packages">Each package and the version text next to it.</param>
/// <param name="IsFinal">True when AMD says that no more drivers are planned.</param>
internal sealed partial record AmdOffer(IReadOnlyList<(string Name, string Version)> Packages, bool IsFinal)
{
    /// <summary>The version of a package: 26.12.1 from "Adrenalin 26.12.1 (WHQL Recommended)".</summary>
    public DriverVersion? VersionOf(string package) => Packages
        .Where(entry => entry.Name.Equals(package, StringComparison.OrdinalIgnoreCase))
        .Select(entry => DriverVersion.TryParse(Number().Match(entry.Version).Value, out var version) ? version : null)
        .FirstOrDefault(version => version is not null);

    [GeneratedRegex(@"\d+(?:\.\d+)+", RegexOptions.CultureInvariant)]
    private static partial Regex Number();
}

/// <summary>AMD's page for one product, with its drivers grouped by operating system.</summary>
internal sealed partial class AmdProductPage
{
    private const int FirstWindows11Build = 22000;
    private readonly Dictionary<string, AmdOffer> _offers = [];

    private AmdProductPage()
    {
    }

    public bool HasWindowsDrivers => _offers.Keys.Any(name => name.StartsWith("Windows", StringComparison.Ordinal));

    /// <exception cref="InvalidDataException">This is not one of AMD's driver pages.</exception>
    public static AmdProductPage Parse(string html)
    {
        if (!Text(Heading().Match(html).Value).Contains("Drivers and Downloads", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException("This is not an AMD driver page.");
        }

        var page = new AmdProductPage();
        foreach (var section in html.Split("class=\"accordion-item\"").Skip(1))
        {
            var packages = section.Split("<article").Skip(1)
                .Select(article => (Text(PackageName().Match(article).Value), Text(PackageVersion().Match(article).Groups[1].Value)))
                .Where(package => package.Item1.Length > 0 && !package.Item1.Contains("Legacy Drivers", StringComparison.Ordinal))
                .ToList();
            if (packages.Count > 0)
            {
                page._offers.TryAdd(
                    Text(SystemName().Match(section).Value),
                    new AmdOffer(packages, section.Contains("no additional driver releases", StringComparison.OrdinalIgnoreCase)));
            }
        }

        return page._offers.Count == 0 && html.Contains("Revision Number", StringComparison.OrdinalIgnoreCase)
            ? throw new InvalidDataException("The drivers on AMD's page could not be read.")
            : page;
    }

    /// <summary>The drivers for this PC's Windows, or null when AMD lists none.</summary>
    public AmdOffer? For(ComputerInfo computer)
    {
        var bits = string.Equals(computer.Architecture, "X86", StringComparison.OrdinalIgnoreCase) ? 32 : 64;
        var is11 = Version.TryParse(computer.WindowsVersion, out var windows) && windows.Build >= FirstWindows11Build;

        // Windows 11 uses the same drivers, and AMD lists its older products only under Windows 10.
        return (is11 ? _offers.GetValueOrDefault("Windows 11 - 64-Bit Edition") : null)
            ?? _offers.GetValueOrDefault($"Windows 10 - {bits}-Bit Edition");
    }

    private static string Text(string html) =>
        Spaces().Replace(WebUtility.HtmlDecode(Tags().Replace(html, " ")), " ").Trim();

    [GeneratedRegex(@"<h1.*?</h1>", RegexOptions.Singleline | RegexOptions.CultureInvariant)]
    private static partial Regex Heading();

    [GeneratedRegex(@"<button.*?</button>", RegexOptions.Singleline | RegexOptions.CultureInvariant)]
    private static partial Regex SystemName();

    [GeneratedRegex(@"<h4.*?</h4>", RegexOptions.Singleline | RegexOptions.CultureInvariant)]
    private static partial Regex PackageName();

    [GeneratedRegex(@"Revision Number</strong>(.*?)</div>", RegexOptions.Singleline | RegexOptions.CultureInvariant)]
    private static partial Regex PackageVersion();

    [GeneratedRegex(@"<[^>]*>", RegexOptions.CultureInvariant)]
    private static partial Regex Tags();

    [GeneratedRegex(@"\s+", RegexOptions.CultureInvariant)]
    private static partial Regex Spaces();
}
