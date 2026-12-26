using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using Udu.Core;

namespace Udu.App;

/// <summary>Downloads installers and opens them.</summary>
public interface IInstallers
{
    /// <inheritdoc cref="DriverDownload.RunAsync" />
    Task<CheckedInstaller> DownloadAsync(InstallerFile file, IProgress<double> progress, CancellationToken cancellation);

    /// <summary>Shows a downloaded file to the user.</summary>
    void Show(CheckedInstaller installer);

    /// <summary>Opens the manufacturer's installer, and waits until the user has closed it.</summary>
    /// <returns>False when the user did not allow it to start.</returns>
    /// <exception cref="Win32Exception">Windows could not start it.</exception>
    Task<bool> OpenAsync(CheckedInstaller installer);
}

/// <summary>The real thing. Never installs silently: Windows asks first, and then the manufacturer's own installer.</summary>
public sealed class Installers(DriverDownload download) : IInstallers
{
    private const int UserSaidNo = 1223;

    public async Task<CheckedInstaller> DownloadAsync(InstallerFile file, IProgress<double> progress, CancellationToken cancellation)
    {
        var installer = await download.RunAsync(file, progress, cancellation).ConfigureAwait(false);
        MarkAsDownloaded(installer.Path);
        return installer;
    }

    public void Show(CheckedInstaller installer)
    {
        ArgumentNullException.ThrowIfNull(installer);

        // The path has no quotation marks, because Windows does not allow them in file names.
        var explorer = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
        Process.Start(explorer, $"/select,\"{installer.Path}\"").Dispose();
    }

    public async Task<bool> OpenAsync(CheckedInstaller installer)
    {
        ArgumentNullException.ThrowIfNull(installer);

        try
        {
            // Through the shell, so that Windows asks for administrator rights when the installer needs them.
            using var process = Process.Start(new ProcessStartInfo(installer.Path)
            {
                UseShellExecute = true,
                WorkingDirectory = Path.GetDirectoryName(installer.Path)!,
            });
            if (process is not null)
            {
                await process.WaitForExitAsync().ConfigureAwait(false);
            }

            return true;
        }
        catch (Win32Exception e) when (e.NativeErrorCode == UserSaidNo)
        {
            return false;
        }
    }

    // As a browser does, so that Windows treats the file as one from the internet and shows who made it before it runs.
    private static void MarkAsDownloaded(string path)
    {
        try
        {
            File.WriteAllText(path + ":Zone.Identifier", "[ZoneTransfer]\r\nZoneId=3\r\n");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            // The drive cannot store the mark. The file has passed every check, and Windows still asks for approval.
        }
    }
}
