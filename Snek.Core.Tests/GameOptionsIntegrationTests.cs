using Snek.Core.Settings;

namespace Snek.Core.Tests;

/// <summary>
/// Runs the real game against an in-memory console, driving it with key presses.
/// </summary>
public class GameOptionsIntegrationTests
{
    private static GameSettings Settings() => new()
    {
        Width = 15,
        Height = 15,
        InitialTicksPerSecond = 8,
        WallCollisionBehavior = WallCollisionBehavior.Portal,
        AudioEnabled = false,
        DebugLogging = false,
    };

    [Fact]
    public async Task SizeChange_RebuildsTheBoard_OnAResizableConsole()
    {
        // Like the web console: resizable, and writing outside the window throws.
        var console = new FakeConsole(canResize: true, width: 30, height: 30);
        var settings = Settings();

        console.Enqueue(ConsoleKey.Escape);                                   // open the menu
        console.Enqueue(ConsoleKey.RightArrow, ConsoleKey.RightArrow);        // width 15 -> 17
        console.Enqueue(ConsoleKey.DownArrow, ConsoleKey.RightArrow);         // height 15 -> 16
        console.Enqueue(ConsoleKey.Escape);                                   // apply & restart
        console.Enqueue(ConsoleKey.Escape, ConsoleKey.UpArrow, ConsoleKey.Enter); // open the menu, select Quit

        await RunWithTimeout(new Game(settings, console).Play());

        Assert.Equal(17, settings.Width);
        Assert.Equal(16, settings.Height);
        Assert.Equal(settings.DisplayWidth, console.WindowWidth);
        Assert.Equal(settings.DisplayHeight + 1, console.WindowHeight);
        Assert.Equal(0, console.PendingKeys);
    }

    [Fact]
    public async Task SettingsChanges_AreAppliedOnlyWhenTheMenuCloses()
    {
        var console = new FakeConsole(canResize: false, width: 80, height: 40);
        var settings = Settings();
        GameSettings? duringMenu = null;

        console.Enqueue(ConsoleKey.Escape);
        console.Enqueue(ConsoleKey.DownArrow, ConsoleKey.DownArrow, ConsoleKey.DownArrow, ConsoleKey.Enter); // speed up: on
        // Snapshot the game's settings when the closing escape is read: the menu has made the change by then, but not applied it.
        var escapes = 0;
        console.OnKeyRead = key => { if (key == ConsoleKey.Escape && ++escapes == 2) duringMenu = settings.Clone(); };
        console.Enqueue(ConsoleKey.Escape);                                   // resume (applies)
        console.Enqueue(ConsoleKey.Escape, ConsoleKey.UpArrow, ConsoleKey.Enter); // quit

        await RunWithTimeout(new Game(settings, console).Play());

        Assert.NotNull(duringMenu);
        Assert.False(duringMenu.IncreaseSpeedOnEnemyDestroyed);
        Assert.True(settings.IncreaseSpeedOnEnemyDestroyed);
        Assert.Equal(15, settings.Width);
    }

    [Fact]
    public async Task FixedSizeConsole_LimitsTheSizeOnOffer()
    {
        // 34 columns fits a grid at most 17 wide (each cell is drawn twice across).
        var console = new FakeConsole(canResize: false, width: 34, height: 40);
        var settings = Settings();

        console.Enqueue(ConsoleKey.Escape);
        for (var i = 0; i < 10; i++) console.Enqueue(ConsoleKey.RightArrow);
        console.Enqueue(ConsoleKey.Escape);                                   // apply & restart
        console.Enqueue(ConsoleKey.Escape, ConsoleKey.UpArrow, ConsoleKey.Enter);

        await RunWithTimeout(new Game(settings, console).Play());

        Assert.Equal(17, settings.Width);
    }

    private static async Task RunWithTimeout(Task play)
    {
        var finished = await Task.WhenAny(play, Task.Delay(TimeSpan.FromSeconds(10)));
        Assert.True(finished == play, "the game did not quit");
        await play; // surface any exception
    }

    private sealed class FakeConsole(bool canResize, int width, int height) : IConsole
    {
        private readonly Queue<ConsoleKey> _keys = new();
        private Position _cursor;

        public ConsoleColor BackgroundColor { get; set; }
        public ConsoleColor ForegroundColor { get; set; }
        public bool CursorVisible { set { } }
        public int WindowWidth { get; private set; } = width;
        public int WindowHeight { get; private set; } = height;
        public bool KeyAvailable => _keys.Count > 0;
        public bool CanResize => canResize;
        public int LargestWindowWidth => canResize ? 1000 : WindowWidth;
        public int LargestWindowHeight => canResize ? 1000 : WindowHeight;
        public int PendingKeys => _keys.Count;
        public Action<ConsoleKey>? OnKeyRead { get; set; }

        public void Enqueue(params ConsoleKey[] keys) { foreach (var key in keys) _keys.Enqueue(key); }

        public Task SetWindowSize(int w, int h) { WindowWidth = w; WindowHeight = h; return Task.CompletedTask; }
        public Task SetBufferSize(int w, int h) => Task.CompletedTask;
        public Task SetCursorPosition(int left, int top) { _cursor = new(left, top); return Task.CompletedTask; }
        public Task Clear() => Task.CompletedTask;

        public Task Write(char value)
        {
            if (_cursor.X < 0 || _cursor.X >= WindowWidth || _cursor.Y < 0 || _cursor.Y >= WindowHeight)
                throw new InvalidOperationException($"Drew outside the {WindowWidth}x{WindowHeight} window at {_cursor}");
            return Task.CompletedTask;
        }

        public Task<ConsoleKeyInfo> ReadKey(bool intercept)
        {
            var key = _keys.Dequeue();
            OnKeyRead?.Invoke(key);
            return Task.FromResult(new ConsoleKeyInfo('\0', key, false, false, false));
        }
    }
}
