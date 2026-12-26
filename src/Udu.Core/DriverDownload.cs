using System.Security.Cryptography;

namespace Udu.Core;

/// <summary>Reads the digital signature of a program.</summary>
public interface ISignatureReader
{
    /// <summary>The company that signed the file, or null when Windows does not fully trust the signature.</summary>
    string? SignerOf(string path);
}

/// <summary>Downloads an installer and keeps it only when it is exactly what the manufacturer published.</summary>
/// <param name="client">Reaches only the manufacturer's own sites.</param>
/// <param name="signatures">Checks who signed the file.</param>
/// <param name="folder">Where to put the downloads.</param>
public sealed class DriverDownload(OfficialSiteClient client, ISignatureReader signatures, string folder)
{
    /// <summary>How long the download may stand still.</summary>
    public TimeSpan Patience { get; init; } = TimeSpan.FromSeconds(60);

    /// <summary>Downloads and checks an installer. On any failure, nothing of it is left behind.</summary>
    /// <param name="file">What to download.</param>
    /// <param name="progress">Told how much is done, from 0 to 1.</param>
    /// <param name="cancellation">Stops the download.</param>
    /// <returns>The checked file. Nobody can change it until it is disposed.</returns>
    /// <exception cref="UnsafeDownloadException">The file is not what the manufacturer published.</exception>
    /// <exception cref="UnofficialLinkException">The download leads away from the manufacturer's sites.</exception>
    /// <exception cref="HttpRequestException">The site cannot be reached or did not return the file.</exception>
    /// <exception cref="IOException">The connection broke, or the file cannot be saved.</exception>
    public async Task<CheckedInstaller> RunAsync(
        InstallerFile file, IProgress<double>? progress = null, CancellationToken cancellation = default)
    {
        ArgumentNullException.ThrowIfNull(file);

        // A new, empty folder each time. Installers can load other files from their own folder, and the general
        // download folder may hold anything.
        var own = Path.Combine(folder, $"{Path.GetFileNameWithoutExtension(file.Name)} {Guid.NewGuid().ToString("N")[..8]}");
        var path = Path.Combine(own, file.Name);
        Directory.CreateDirectory(own);
        try
        {
            // Under another name first, so that a stopped program never leaves half an installer that can be opened.
            await SaveAsync(file, path + ".partial", progress, cancellation).ConfigureAwait(false);
            File.Move(path + ".partial", path);

            // From here on the file can be read but not changed, so what was checked is what will be opened.
            var held = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            try
            {
                await CheckAsync(file, held, cancellation).ConfigureAwait(false);
                return new CheckedInstaller(path, held);
            }
            catch
            {
                await held.DisposeAsync().ConfigureAwait(false);
                throw;
            }
        }
        catch
        {
            Remove(own);
            throw;
        }
    }

    private async Task SaveAsync(InstallerFile file, string path, IProgress<double>? progress, CancellationToken cancellation)
    {
        // A large driver can take long, so only a download that stands still is given up.
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        limit.CancelAfter(Patience);
        try
        {
            using var response = await client.OpenAsync(file.Maker, file.Link, limit.Token).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();
            var from = await response.Content.ReadAsStreamAsync(limit.Token).ConfigureAwait(false);
            await using var _ = from.ConfigureAwait(false);
            var to = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            await using var __ = to.ConfigureAwait(false);

            var buffer = new byte[1 << 17];
            long done = 0;
            int count;
            while ((count = await from.ReadAsync(buffer, limit.Token).ConfigureAwait(false)) > 0)
            {
                done += count;
                if (done > file.Size)
                {
                    throw new UnsafeDownloadException("The file is larger than the manufacturer says.");
                }

                await to.WriteAsync(buffer.AsMemory(0, count), limit.Token).ConfigureAwait(false);
                progress?.Report((double)done / file.Size);
                limit.CancelAfter(Patience);
            }

            if (done < file.Size)
            {
                throw new IOException("The connection broke before the download was complete.");
            }
        }
        catch (OperationCanceledException) when (!cancellation.IsCancellationRequested)
        {
            throw new IOException("The site stopped sending the file.");
        }
    }

    private async Task CheckAsync(InstallerFile file, FileStream held, CancellationToken cancellation)
    {
        var sha256 = Convert.ToHexString(await SHA256.HashDataAsync(held, cancellation).ConfigureAwait(false));
        if (!sha256.Equals(file.Sha256, StringComparison.OrdinalIgnoreCase))
        {
            throw new UnsafeDownloadException("The file is not the one that the manufacturer published.");
        }

        var signer = signatures.SignerOf(held.Name);
        if (signer is null || !file.Maker.Signatures.Contains(signer, StringComparer.OrdinalIgnoreCase))
        {
            throw new UnsafeDownloadException(signer is null
                ? "The file has no valid digital signature."
                : $"The file is signed by {DisplayText.Clean(signer)}, not by {file.Maker.Name}.");
        }
    }

    private static void Remove(string own)
    {
        try
        {
            Directory.Delete(own, recursive: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // For example, a virus scanner still reads the file. It is never opened.
        }
    }
}

/// <summary>A downloaded installer that passed every check. It cannot be changed until this is disposed.</summary>
public sealed class CheckedInstaller(string path, IDisposable hold) : IDisposable
{
    public string Path { get; } = path;

    public void Dispose() => hold.Dispose();
}

/// <summary>A downloaded file is not what the manufacturer published, so it was deleted.</summary>
public sealed class UnsafeDownloadException : Exception
{
    public UnsafeDownloadException()
    {
    }

    public UnsafeDownloadException(string message)
        : base(message)
    {
    }

    public UnsafeDownloadException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
