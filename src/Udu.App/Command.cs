using System.Windows.Input;

namespace Udu.App;

/// <summary>Connects a button to an action.</summary>
internal sealed class Command(Action run, Func<bool> canRun) : ICommand
{
    public event EventHandler? CanExecuteChanged
    {
        add => CommandManager.RequerySuggested += value;
        remove => CommandManager.RequerySuggested -= value;
    }

    public bool CanExecute(object? parameter) => canRun();

    public void Execute(object? parameter) => run();
}
