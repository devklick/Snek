using System.Diagnostics;
using Snek.Core.Events;

namespace Snek.Core;

/// <summary>
/// Tracks how long the current game has been played for.
/// </summary>
/// <remarks>
/// This deliberately has no background timer. The game loop calls <see cref="Poll"/> on every iteration,
/// so <see cref="Updated"/> is always raised on the game loop and never draws to the display concurrently with it.
/// </remarks>
public class GamePlayTimer
{
    public GamePlayTimerUpdatedEventHandler? Updated { get; set; }
    private readonly Stopwatch _stopwatch = new();
    private long _lastReportedSecond = -1;

    public void Start() => _stopwatch.Start();

    public void Stop() => _stopwatch.Stop();

    public void Reset()
    {
        _stopwatch.Reset();
        Report();
    }

    /// <summary>
    /// Raises <see cref="Updated"/> if the elapsed time has ticked over to a new second since it was last reported.
    /// </summary>
    public void Poll()
    {
        if ((long)_stopwatch.Elapsed.TotalSeconds != _lastReportedSecond) Report();
    }

    private void Report()
    {
        _lastReportedSecond = (long)_stopwatch.Elapsed.TotalSeconds;
        Updated?.Invoke(this, new(TimeSpan.FromSeconds(_lastReportedSecond)));
    }
}
