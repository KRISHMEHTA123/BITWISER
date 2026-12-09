using System.Windows.Input;

namespace PCGuardian.App.ViewModels;

public sealed class AsyncParameterRelayCommand<T>(Func<T, Task> execute) : ICommand
{
    private bool _isExecuting;

    public event EventHandler? CanExecuteChanged;

    public bool CanExecute(object? parameter) => !_isExecuting && parameter is T;

    public async void Execute(object? parameter)
    {
        if (parameter is not T value || _isExecuting) return;
        _isExecuting = true;
        CanExecuteChanged?.Invoke(this, EventArgs.Empty);
        try { await execute(value); }
        finally
        {
            _isExecuting = false;
            CanExecuteChanged?.Invoke(this, EventArgs.Empty);
        }
    }
}
