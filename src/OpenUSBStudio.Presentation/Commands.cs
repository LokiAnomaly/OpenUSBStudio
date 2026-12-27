// SPDX-License-Identifier: GPL-3.0-or-later
using System.Windows.Input;

namespace OpenUSBStudio.Presentation;

public sealed class Command(Action<object?> execute) : ICommand
{
    public Command(Action execute) : this(_ => execute()) { }
    public event EventHandler? CanExecuteChanged { add { } remove { } }
    public bool CanExecute(object? parameter) => true;
    public void Execute(object? parameter) => execute(parameter);
}

/// <summary>Runs one at a time and hands every failure to <paramref name="failed"/>.</summary>
public sealed class AsyncCommand(Func<Task> execute, Action<Exception> failed) : ICommand
{
    private bool _running;
    public event EventHandler? CanExecuteChanged;
    public bool CanExecute(object? parameter) => !_running;
    public async void Execute(object? parameter) => await RunAsync();

    public async Task RunAsync()
    {
        if (_running) return;
        Set(true);
        try { await execute(); }
        catch (OperationCanceledException) { }
        catch (Exception e) { failed(e); }
        finally { Set(false); }
    }

    private void Set(bool running)
    {
        _running = running;
        CanExecuteChanged?.Invoke(this, EventArgs.Empty);
    }
}
