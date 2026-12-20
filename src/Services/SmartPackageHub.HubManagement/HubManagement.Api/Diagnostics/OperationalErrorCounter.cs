using System.Collections.Concurrent;

namespace SmartPackageHub.HubManagement.Api.Diagnostics;

/// <summary>Counts recent HTTP 5xx responses for ops spike alerts.</summary>
public sealed class OperationalErrorCounter
{
    private readonly ConcurrentQueue<long> _utcTicks = new();

    /// <summary>Records one server error at the current UTC time.</summary>
    public void Record() => _utcTicks.Enqueue(DateTime.UtcNow.Ticks);

    /// <summary>Returns how many recorded errors are still inside <paramref name="window"/>.</summary>
    public int CountSince(TimeSpan window)
    {
        var cutoff = DateTime.UtcNow.Ticks - window.Ticks;
        while (_utcTicks.TryPeek(out var ticks) && ticks < cutoff)
        {
            _utcTicks.TryDequeue(out _);
        }

        return _utcTicks.Count;
    }
}
