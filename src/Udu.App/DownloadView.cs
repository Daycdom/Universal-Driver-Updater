using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Windows.Input;
using Udu.Core;

namespace Udu.App;

/// <summary>Lets only one download or installer run at a time, because two installers can disturb each other.</summary>
public sealed class Downloads(IInstallers installers)
{
    private CancellationTokenSource? _stop;

    public IInstallers Installers { get; } = installers;

    public bool IsBusy { get; private set; }

    /// <summary>Stops a download. An installer that is already open is left alone.</summary>
    public void Stop() => _stop?.Cancel();

    internal async Task RunAsync(Func<CancellationToken, Task> work)
    {
        if (IsBusy)
        {
            return;
        }

        using var stop = new CancellationTokenSource();
        _stop = stop;
        IsBusy = true;
        CommandManager.InvalidateRequerySuggested();
        try
        {
            await work(stop.Token);
        }
        finally
        {
            _stop = null;
            IsBusy = false;
            CommandManager.InvalidateRequerySuggested();
        }
    }
}

/// <summary>The buttons that download a driver, and what became of it.</summary>
public sealed class DownloadView : Observable
{
    private readonly Downloads _queue;
    private readonly InstallerFile _file;

    public DownloadView(InstallerFile file, Downloads queue, string part)
    {
        ArgumentNullException.ThrowIfNull(file);
        ArgumentNullException.ThrowIfNull(queue);

        (_file, _queue) = (file, queue);
        var megabytes = Math.Max(1, Math.Round(file.Size / 1e6));
        Source = string.Create(CultureInfo.CurrentCulture, $"From {file.Link.Uri.IdnHost}, {megabytes:N0} MB");
        InstallName = $"Download and install the driver for {part}";
        DownloadName = $"Download the driver for {part} now";
        StopName = $"Stop the download for {part}";
        InstallCommand = new Command(() => _ = RunAsync(install: true), () => !_queue.IsBusy);
        DownloadCommand = new Command(() => _ = RunAsync(install: false), () => !_queue.IsBusy);
        StopCommand = new Command(_queue.Stop, () => IsDownloading);
    }

    public ICommand InstallCommand { get; }

    public ICommand DownloadCommand { get; }

    public ICommand StopCommand { get; }

    /// <summary>Where the file comes from and how large it is, shown before anything is downloaded.</summary>
    public string Source { get; }

    // For a screen reader, because the buttons alone do not tell which part they are for.
    public string InstallName { get; }

    public string DownloadName { get; }

    public string StopName { get; }

    /// <summary>What is happening or how it ended. Screen readers read each change aloud.</summary>
    public string Status { get; private set => Set(ref field, value); } = "";

    /// <summary>From 0 to 100.</summary>
    public double Progress { get; private set => Set(ref field, value); }

    public bool IsDownloading { get; private set => Set(ref field, value); }

    public Task RunAsync(bool install) => _queue.RunAsync(async stop =>
    {
        try
        {
            Progress = 0;
            IsDownloading = true;
            Status = "Downloading…";
            var progress = new Progress<double>(done => Progress = 100 * done);
            using var installer = await Task.Run(() => _queue.Installers.DownloadAsync(_file, progress, stop), stop);
            IsDownloading = false;
            if (!install)
            {
                Status = $"Downloaded. The file is complete and signed by {_file.Maker.Name}.";
                _queue.Installers.Show(installer);
                return;
            }

            Status = $"The file is complete and signed by {_file.Maker.Name}. Follow the steps in {_file.Maker.Name}'s installer.";
            Status = await Task.Run(() => _queue.Installers.OpenAsync(installer))
                ? "The installer has closed. Check your PC again to see the result."
                : "Nothing was installed, because the installer was not allowed to start. The file is in your download folder.";
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested)
        {
            Status = "Stopped. The unfinished file was deleted.";
        }
        catch (UnsafeDownloadException e)
        {
            Status = $"The file was deleted, because it may not be safe. {e.Message}";
        }
        catch (UnofficialLinkException)
        {
            Status = $"The download was blocked, because it led away from {_file.Maker.Name}'s own sites.";
        }
        catch (Win32Exception e)
        {
            Status = $"Windows could not open the file: {DisplayText.Clean(e.Message)} It is in your download folder.";
        }
        catch (Exception e) when (e is HttpRequestException or IOException or UnauthorizedAccessException)
        {
            Status = $"The download did not finish: {DisplayText.Clean(e.Message)}";
        }
        finally
        {
            IsDownloading = false;
        }
    });
}
