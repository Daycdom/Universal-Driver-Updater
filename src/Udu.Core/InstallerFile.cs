using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;

namespace Udu.Core;

/// <summary>An installer that the manufacturer describes well enough to check it after the download.</summary>
public sealed partial record InstallerFile
{
    private InstallerFile(Manufacturer maker, HttpsLink link, string name, string sha256, long size) =>
        (Maker, Link, Name, Sha256, Size) = (maker, link, name, sha256, size);

    /// <summary>Whose signature the file must carry.</summary>
    public Manufacturer Maker { get; }

    public HttpsLink Link { get; }

    /// <summary>The file's name, such as "driver.exe".</summary>
    public string Name { get; }

    public string Sha256 { get; }

    /// <summary>The size in bytes.</summary>
    public long Size { get; }

    /// <summary>Fails when anything that is needed to check the file is missing or cannot be right.</summary>
    public static bool TryCreate(
        Manufacturer maker, HttpsLink link, string? sha256, long size, [NotNullWhen(true)] out InstallerFile? file)
    {
        ArgumentNullException.ThrowIfNull(maker);
        ArgumentNullException.ThrowIfNull(link);

        // The name comes from the internet, so it may only be a plain name of a program.
        var name = link.Uri.Segments[^1];
        file = maker.Signatures.Count > 0 && maker.Owns(link) && size > 0 && ProgramName().IsMatch(name) && Sha256Text().IsMatch(sha256 ?? "")
            ? new InstallerFile(maker, link, name, sha256!, size)
            : null;
        return file is not null;
    }

    [GeneratedRegex(@"^[A-Z0-9][A-Z0-9_.-]{0,180}\.exe$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ProgramName();

    [GeneratedRegex(@"^[0-9A-F]{64}$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Sha256Text();
}
