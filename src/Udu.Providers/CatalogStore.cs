using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using Udu.Core;

namespace Udu.Providers;

/// <summary>
/// Reads manufacturers' driver catalogs, and keeps a copy on this PC so that they are not downloaded every time.
/// </summary>
/// <param name="client">Downloads what is missing or out of date.</param>
/// <param name="folder">Where to keep the copies, or null to keep them only while the program runs.</param>
public sealed class CatalogStore(OfficialSiteClient client, string? folder)
{
    private static readonly TimeSpan KeepUnused = TimeSpan.FromDays(60);
    private readonly ConcurrentDictionary<string, Lazy<Task<object>>> _read = new();

    public static string DefaultFolder => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "UniversalDriverUpdater", "Catalogs");

    /// <summary>Reads a catalog. Each is read once per run, and a failure is remembered too.</summary>
    /// <param name="maker">Whose catalog it is.</param>
    /// <param name="link">Where it is.</param>
    /// <param name="maxAge">How old a saved copy may be.</param>
    /// <param name="parse">Reads the content. It throws when the content is damaged.</param>
    /// <param name="sha256">What the content must match, when the manufacturer gives it.</param>
    /// <param name="cancellation">Stops the download.</param>
    internal async Task<T> ReadAsync<T>(
        Manufacturer maker, HttpsLink link, TimeSpan maxAge, Func<byte[], T> parse, string? sha256,
        CancellationToken cancellation)
        where T : class
    {
        var read = _read.GetOrAdd(link.Uri.AbsoluteUri, _ => new(async () =>
            await LoadAsync(maker, link, maxAge, parse, sha256, cancellation).ConfigureAwait(false)));
        return (T)await read.Value.ConfigureAwait(false);
    }

    private async Task<T> LoadAsync<T>(
        Manufacturer maker, HttpsLink link, TimeSpan maxAge, Func<byte[], T> parse, string? sha256,
        CancellationToken cancellation)
        where T : class
    {
        var file = folder is null ? null : Path.Combine(folder, NameFor(link));
        if (ReadCopy(file, maxAge) is { } copy)
        {
            try
            {
                return Parse(copy);
            }
            catch (InvalidDataException)
            {
                // The copy is damaged, so download it again.
            }
        }

        var content = await client.ReadFileAsync(maker, link, cancellation).ConfigureAwait(false);
        var result = Parse(content);
        SaveCopy(file, content);
        return result;

        T Parse(byte[] bytes) => sha256 is null
            || sha256.Equals(Convert.ToHexString(SHA256.HashData(bytes)), StringComparison.OrdinalIgnoreCase)
                ? parse(bytes)
                : throw new InvalidDataException($"A catalog from {maker.Name} is damaged.");
    }

    private static string NameFor(HttpsLink link) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(link.Uri.AbsoluteUri)))[..32] + ".catalog";

    private static byte[]? ReadCopy(string? file, TimeSpan maxAge)
    {
        try
        {
            // A date in the future means that the clock was wrong, so the age is unknown.
            return file is not null && File.Exists(file)
                && DateTime.UtcNow - File.GetLastWriteTimeUtc(file) is var age && age >= TimeSpan.Zero && age <= maxAge
                    ? File.ReadAllBytes(file)
                    : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    // Written under another name first, so that a stopped program never leaves half a catalog.
    private void SaveCopy(string? file, byte[] content)
    {
        if (file is null)
        {
            return;
        }

        try
        {
            Directory.CreateDirectory(folder!);
            var unfinished = $"{file}.{Guid.NewGuid():N}";
            File.WriteAllBytes(unfinished, content);
            File.Move(unfinished, file, overwrite: true);
            foreach (var old in Directory.EnumerateFiles(folder!, "*.catalog*")
                .Where(old => DateTime.UtcNow - File.GetLastWriteTimeUtc(old) > KeepUnused))
            {
                File.Delete(old);
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Without a copy, the next run only takes longer.
        }
    }
}
