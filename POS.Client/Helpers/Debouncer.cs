namespace POS.Client.Helpers;

/// <summary>Runs an action after a pause; a new call within the pause replaces the one waiting.</summary>
public sealed class Debouncer
{
    private readonly TimeSpan _pause;
    private CancellationTokenSource? _waiting;

    public Debouncer(TimeSpan pause) => _pause = pause;

    public async Task RunAsync(Func<Task> action)
    {
        Cancel();
        var mine = _waiting = new CancellationTokenSource();
        try { await Task.Delay(_pause, mine.Token); }
        catch (OperationCanceledException) { return; }
        if (mine.IsCancellationRequested) return;
        await action();
    }

    public void Cancel()
    {
        _waiting?.Cancel();
        _waiting = null;
    }
}
