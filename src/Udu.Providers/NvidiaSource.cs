using System.Globalization;
using Udu.Core;

namespace Udu.Providers;

/// <summary>
/// Points to NVIDIA's driver page. NVIDIA's terms do not allow programs to read its site, so this never
/// connects to it and cannot tell whether a newer version exists.
/// </summary>
public sealed class NvidiaSource : IDriverSource
{
    public Task<SourceAnswer> AskAsync(DriverQuestion question, CancellationToken cancellation)
    {
        ArgumentNullException.ThrowIfNull(question);

        var part = question.Part;
        return Task.FromResult<SourceAnswer>(new SourceAnswer.ProductPage(
            question.Manufacturer.Name,
            question.Manufacturer.PageFor(part.Type),
            LookFor: part.Name,
            Installed: part.Type == PartType.Graphics ? OwnVersion(part.Device.Driver?.Version) : null));
    }

    /// <summary>
    /// Converts Windows' number to NVIDIA's, which is its last five digits: 32.0.15.6636 is NVIDIA's 566.36.
    /// </summary>
    public static DriverVersion? OwnVersion(DriverVersion? windows)
    {
        var parts = windows?.ToString().Split('.');
        if (parts is not { Length: 4 } || parts[3].Length > 4)
        {
            return null;
        }

        var digits = parts[2][^1] + parts[3].PadLeft(4, '0');
        var major = int.Parse(digits[..3], CultureInfo.InvariantCulture);
        return major >= 100 && DriverVersion.TryParse($"{major}.{digits[3..]}", out var version) ? version : null;
    }
}
