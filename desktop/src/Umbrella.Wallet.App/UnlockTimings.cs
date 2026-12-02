using System.Diagnostics;

namespace Umbrella.Wallet.App;

/// <summary>
/// How long each step of the last unlock took on the UI thread (roadmap N.3). Kept in memory for this
/// session only: never written to disk, never sent anywhere (NO-TELEMETRY). The performance test reads it
/// to hold the unlock to its targets, and a person can see it in the diagnostics.
/// </summary>
public sealed class UnlockTimings
{
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly List<(string Step, double Ms)> _steps = [];
    private double _last;

    /// <summary>The most recent unlock's steps, in order.</summary>
    public static UnlockTimings? Last { get; private set; }

    public static UnlockTimings Start() => Last = new UnlockTimings();

    /// <summary>The unlock already being timed (from the password check), or a new one when the wallet
    /// opens another way (create, import, switch).</summary>
    public static UnlockTimings Continue() => Last is { Finished: false } running ? running : Start();

    /// <summary>True once the wallet is open; the next unlock starts a new record.</summary>
    public bool Finished { get; private set; }

    public void Finish() => Finished = true;

    /// <summary>Ends the step that was running and names it.</summary>
    public void Mark(string step)
    {
        var now = _clock.Elapsed.TotalMilliseconds;
        _steps.Add((step, now - _last));
        _last = now;
    }

    public IReadOnlyList<(string Step, double Ms)> Steps => _steps;

    public double TotalMs => _last;

    public override string ToString() =>
        string.Join(", ", _steps.ToArray().Select(s => $"{s.Step} {s.Ms:0} ms")) + $" (total {TotalMs:0} ms)";
}

/// <summary>
/// UI-thread work that took long enough to be felt (50 ms or more), kept in memory for the session only,
/// for the performance harness and tests. Never written anywhere and never sent (NO-TELEMETRY).
/// </summary>
public static class UiWork
{
    private static readonly System.Collections.Concurrent.ConcurrentQueue<(string Name, double Ms)> Slow = new();

    public static void Time(string name, Action work)
    {
        var clock = Stopwatch.StartNew();
        try { work(); }
        finally
        {
            var ms = clock.Elapsed.TotalMilliseconds;
            if (ms >= 50)
            {
                Slow.Enqueue((name, ms));
                while (Slow.Count > 200) Slow.TryDequeue(out _);
            }
        }
    }

    /// <summary>Everything recorded so far, and empties the record.</summary>
    public static IReadOnlyList<(string Name, double Ms)> Drain()
    {
        var list = new List<(string, double)>();
        while (Slow.TryDequeue(out var item)) list.Add(item);
        return list;
    }
}
