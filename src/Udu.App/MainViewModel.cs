using System.ComponentModel;
using System.IO;
using System.Windows.Input;
using Udu.Core;

namespace Udu.App;

/// <summary>What the window shows. Knows nothing about controls, so it can be tested on its own.</summary>
public sealed class MainViewModel : Observable
{
    private readonly Func<HardwareScan> _scan;
    private readonly DriverChecker _checker;
    private IReadOnlyList<ResultGroup> _results = [];
    private IReadOnlyList<(Attention Attention, GroupView View)> _groups = [];
    private Action? _stop;

    /// <param name="scan">Reads the hardware.</param>
    /// <param name="checker">Finds the drivers.</param>
    /// <param name="downloads">Downloads and opens installers, or null when the results are for another PC.</param>
    public MainViewModel(Func<HardwareScan> scan, DriverChecker checker, Downloads? downloads = null)
    {
        Downloads = downloads;
        _scan = scan;
        _checker = checker;
        CheckCommand = new Command(() => _ = CheckAsync(), () => !IsBusy && Downloads is not { IsBusy: true });
        StopCommand = new Command(() => _stop?.Invoke(), () => IsBusy);
    }

    public Downloads? Downloads { get; }

    public ICommand CheckCommand { get; }

    public ICommand StopCommand { get; }

    /// <summary>The PC that was checked, such as "Dell XPS 15 9520".</summary>
    public string Computer { get; private set => Set(ref field, value); } = "";

    /// <summary>One sentence on what is happening or what was found. Screen readers read each change aloud.</summary>
    public string Status { get; private set => Set(ref field, value); } =
        "See which drivers your PC has, and where each manufacturer offers newer ones. Nothing is installed unless you choose it.";

    public bool IsBusy
    {
        get;
        private set
        {
            Set(ref field, value);
            CommandManager.InvalidateRequerySuggested();
        }
    }

    /// <summary>From 0 to 100.</summary>
    public double Progress { get; private set => Set(ref field, value); }

    /// <summary>True while it is not known how long the work takes.</summary>
    public bool IsScanning { get; private set => Set(ref field, value); }

    public bool HasResults { get; private set => Set(ref field, value); }

    /// <summary>Also show the parts that need nothing.</summary>
    public bool ShowAll
    {
        get;
        set
        {
            Set(ref field, value);
            ShowGroups();
        }
    }

    public string ShowAllText { get; private set => Set(ref field, value); } = "";

    public IReadOnlyList<GroupView> Groups { get; private set => Set(ref field, value); } = [];

    public async Task CheckAsync()
    {
        if (IsBusy || Downloads is { IsBusy: true })
        {
            return;
        }

        using var stop = new CancellationTokenSource();
        _stop = stop.Cancel;
        IsBusy = true;
        IsScanning = true;
        Progress = 0;
        Status = "Reading your hardware…";
        try
        {
            // Both steps run away from the window, so that it keeps responding.
            var scan = await Task.Run(_scan, stop.Token);
            Computer = NameOf(scan.Computer);
            Status = "Checking the manufacturers' sites…";
            IsScanning = false;

            var progress = new Progress<(int Done, int Total)>(at => Progress = 100.0 * at.Done / at.Total);
            var parts = await Task.Run(() => _checker.CheckAsync(scan, progress, stop.Token), stop.Token);

            _results = ResultGroup.From(parts);
            _groups = [.. _results.Select(group => (group.Attention, new GroupView(group, Downloads)))];
            HasResults = true;
            ShowGroups();
            Status = Summary(parts.Count);
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested)
        {
            Status = "Stopped." + (HasResults ? " The results below are from the last check." : "");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException or Win32Exception)
        {
            Status = $"The check did not finish: {DisplayText.Clean(e.Message)}" + (HasResults ? " The results below are from the last check." : "");
        }
        finally
        {
            _stop = null;
            IsScanning = false;
            IsBusy = false;
        }
    }

    private static string NameOf(ComputerInfo computer) => DisplayText.Clean(
        computer.Model is not null
            ? $"{computer.Maker} {computer.Model}"
            : computer.BoardModel is not null
                ? $"PC with the motherboard {computer.BoardMaker} {computer.BoardModel}"
                : "This PC");

    private string Summary(int total)
    {
        int Count(Attention attention) => _results.FirstOrDefault(group => group.Attention == attention)?.Parts.Count ?? 0;

        var problems = Count(Attention.NoDriver) + Count(Attention.NotWorking);
        var updates = Count(Attention.UpdateAvailable);
        var failed = Count(Attention.NotChecked);
        var found = new List<string>();
        if (problems > 0)
        {
            found.Add(problems == 1 ? "1 needs attention" : $"{problems} need attention");
        }

        if (updates > 0)
        {
            found.Add(updates == 1 ? "1 has a newer driver" : $"{updates} have a newer driver");
        }

        if (failed > 0)
        {
            found.Add($"{failed} could not be checked");
        }

        var parts = total == 1 ? "1 part checked" : $"{total} parts checked";
        return found.Count == 0 ? $"{parts}. No problems or known updates were found." : $"{parts}: {string.Join(", ", found)}.";
    }

    private void ShowGroups()
    {
        var fine = _results.FirstOrDefault(group => group.Attention == Attention.Fine)?.Parts.Count ?? 0;
        ShowAllText = fine == 1 ? "Also show the 1 part that needs nothing" : $"Also show the {fine} parts that need nothing";
        Groups = [.. _groups.Where(group => ShowAll || group.Attention != Attention.Fine).Select(group => group.View)];
    }
}
