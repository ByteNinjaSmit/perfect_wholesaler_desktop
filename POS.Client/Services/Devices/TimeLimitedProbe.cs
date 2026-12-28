namespace POS.Client.Services.Devices;

/// <summary>
/// Runs a blocking read on the thread pool with a time limit. While one read is stuck (hung spooler) no
/// second one is started and callers get the last good value at once, so threads never pile up.
/// </summary>
public sealed class TimeLimitedProbe<T> where T : class
{
    private readonly Func<T> _read;
    private readonly TimeSpan _limit;
    private readonly object _gate = new();
    private Task<T>? _running;
    private bool _overdue;
    private T? _last;

    public TimeLimitedProbe(Func<T> read, TimeSpan limit)
    {
        _read = read;
        _limit = limit;
    }

    /// <returns>The fresh value, else the last good one; null when nothing was ever read.</returns>
    public async Task<T?> ReadAsync()
    {
        Task<T> task;
        lock (_gate)
        {
            if (_running is { IsCompleted: false } && _overdue) return _last;
            task = _running ??= Task.Run(_read);
        }

        try
        {
            var value = await task.WaitAsync(_limit).ConfigureAwait(false);
            Finish(task, value);
        }
        catch (TimeoutException) when (!task.IsCompleted)
        {
            lock (_gate) _overdue = true;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Trace.TraceWarning($"Device probe failed: {ex.Message}");
            Finish(task, null);
        }
        lock (_gate) return _last;
    }

    private void Finish(Task<T> task, T? value)
    {
        lock (_gate)
        {
            if (value != null) _last = value;
            if (_running != task) return;
            _running = null;
            _overdue = false;
        }
    }
}
