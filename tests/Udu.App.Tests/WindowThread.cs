using System.Windows.Threading;

namespace Udu.App.Tests;

/// <summary>Windows need a thread of their own. All tests in this collection share one, and the app's theme.</summary>
public sealed class WindowThread : IDisposable
{
    private readonly Thread _thread;
    private readonly TaskCompletionSource<Dispatcher> _started = new();

    public WindowThread()
    {
        _thread = new Thread(() =>
        {
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
            var app = new App { ShutdownMode = System.Windows.ShutdownMode.OnExplicitShutdown };
            app.InitializeComponent();
            _started.SetResult(Dispatcher.CurrentDispatcher);
            Dispatcher.Run();
        });
        _thread.SetApartmentState(ApartmentState.STA);
        _thread.IsBackground = true;
        _thread.Start();
    }

    public async Task RunAsync(Func<Task> test)
    {
        var dispatcher = await _started.Task;
        await (await dispatcher.InvokeAsync(test)).WaitAsync(TimeSpan.FromMinutes(1));
    }

    /// <summary>Lets the window finish drawing.</summary>
    public static async Task IdleAsync() => await Dispatcher.CurrentDispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);

    public void Dispose() => _started.Task.Result.InvokeShutdown();
}

[CollectionDefinition(nameof(WindowThread))]
public sealed class WindowTests : ICollectionFixture<WindowThread>;
