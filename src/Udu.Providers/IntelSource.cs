using System.Globalization;
using System.Text.RegularExpressions;
using Udu.Core;

namespace Udu.Providers;

/// <summary>
/// Points to Intel's driver page for each generation of graphics. Intel's site turns programs away, so this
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

    /// <summary>Every page this can point to, for the link test.</summary>
    public static IReadOnlyList<string> Pages { get; } =
        [.. new[] { Arc, Gen11To14, Gen7To10, Gen6, Gen4To5 }.Select(driver => Downloads + driver.Path)];

    public Task<SourceAnswer> AskAsync(DriverQuestion question, CancellationToken cancellation)
    {
        ArgumentNullException.ThrowIfNull(question);

        var (maker, _, part, computer) = question;
        var driver = part.Type == PartType.Graphics ? Find(part.Name, computer.Processor) : null;
        return Task.FromResult<SourceAnswer>(
            driver is not null && HttpsLink.TryCreate(Downloads + driver.Path, out var page)
                ? new SourceAnswer.ProductPage(maker.Name, page, driver.IsFinal)
                : new SourceAnswer.ProductPage(maker.Name, maker.PageFor(part.Type), LookFor: part.Name));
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

    private sealed record Driver(string Path, bool IsFinal = false);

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
