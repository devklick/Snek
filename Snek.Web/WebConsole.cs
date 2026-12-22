using System.Text;
using System.Web;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Snek.Core;

namespace Snek.Web;

public class WebConsole : IConsole
{
    public ConsoleColor BackgroundColor { get; set; }
    public ConsoleColor ForegroundColor { get; set; }
    public bool CursorVisible { set { } }
    public int WindowWidth { get; set; } = 30;
    public int WindowHeight { get; set; } = 30;
    private const int _delay = 1; // milliseconds

    public bool KeyAvailable => _inputs.Any();

    // The view is just an array, so it can be resized to whatever the game needs.
    public bool CanResize => true;
    public int LargestWindowWidth => 1000;
    public int LargestWindowHeight => 1000;
    public Action? TriggerRefresh;
    public bool StateHasChanged { get; set; } = false;
    private Position _cursorPosition = Position.Default;

    public bool UpdatesEnabled { get; set; }

    private Cell[,] View;

    /// <summary>
    /// The rendered HTML for each row, rebuilt only when a cell in that row changes.
    /// Re-rendering only the changed rows keeps large grids responsive.
    /// </summary>
    private MarkupString[] _rows = [];
    private bool[] _dirtyRows = [];

    private readonly Queue<ConsoleKeyInfo> _inputs = new();

    public WebConsole()
    {
        View = new Cell[WindowHeight, WindowWidth];
        ResetRows();
    }

    private void ResetRows()
    {
        _rows = new MarkupString[View.GetLength(0)];
        _dirtyRows = Enumerable.Repeat(true, View.GetLength(0)).ToArray();
    }
    public async Task Clear()
    {
        for (int row = 0; row < View.GetLength(0); row++)
        {
            for (int column = 0; column < View.GetLength(1); column++)
            {
                View[row, column] = new Cell(column, row, BackgroundColor, ForegroundColor, ' ');
            }
        }
        ResetRows();
        StateHasChanged = true;
        await Task.CompletedTask;
    }

    public async Task<ConsoleKeyInfo> ReadKey(bool intercept)
    {
        while (!KeyAvailable)
        {
            await Refresh();
        }
        return ReadKeyNoRefresh(intercept);
    }

    public async Task SetBufferSize(int width, int height)
    {
        await Task.CompletedTask;
    }

    public async Task SetCursorPosition(int left, int top)
    {
        _cursorPosition = new Position(left, top);
        await Task.CompletedTask;
    }

    public async Task SetWindowSize(int width, int height)
    {
        WindowWidth = width;
        WindowHeight = height;
        View = new Cell[height, width];
        await Clear();
        StateHasChanged = true;
    }

    public Task Write(char value)
    {
        // No refresh here: the game refreshes the page once per loop, rather than once per character.
        View[_cursorPosition.Y, _cursorPosition.X] = new Cell(_cursorPosition.X, _cursorPosition.Y, BackgroundColor, ForegroundColor, value);
        _dirtyRows[_cursorPosition.Y] = true;
        StateHasChanged = true;
        return Task.CompletedTask;
    }

    private ConsoleKeyInfo ReadKeyNoRefresh(bool capture)
    {
        if (!KeyAvailable)
        {
            throw new InvalidOperationException("attempting a no refresh ReadKey with an empty input buffer");
        }
        var keyInfo = _inputs.Dequeue();

        return keyInfo;
    }
    public async Task Refresh()
    {
        if (StateHasChanged && UpdatesEnabled)
        {
            TriggerRefresh?.Invoke();
        }
        await Task.Delay(_delay);
    }
    public async Task ForceRefresh()
        => TriggerRefresh?.Invoke();

    public void EnqueueInput(ConsoleKey key, bool shift = false, bool alt = false, bool control = false)
    {
        char c = key switch
        {
            >= ConsoleKey.A and <= ConsoleKey.Z => (char)(key - ConsoleKey.A + 'a'),
            >= ConsoleKey.D0 and <= ConsoleKey.D9 => (char)(key - ConsoleKey.D0 + '0'),
            ConsoleKey.Enter => '\n',
            ConsoleKey.Backspace => '\b',
            ConsoleKey.OemPeriod => '.',
            ConsoleKey.OemMinus => '-',
            _ => '\0',
        };
        _inputs.Enqueue(new(shift ? char.ToUpper(c) : c, key, shift, alt, control));
    }

    public void OnKeyDown(KeyboardEventArgs e)
    {
        switch (e.Key)
        {
            case "Home": EnqueueInput(ConsoleKey.Home); break;
            case "End": EnqueueInput(ConsoleKey.End); break;
            case "Backspace": EnqueueInput(ConsoleKey.Backspace); break;
            case " ": EnqueueInput(ConsoleKey.Spacebar); break;
            case "Delete": EnqueueInput(ConsoleKey.Delete); break;
            case "Enter": EnqueueInput(ConsoleKey.Enter); break;
            case "Escape": EnqueueInput(ConsoleKey.Escape); break;
            case "ArrowLeft": EnqueueInput(ConsoleKey.LeftArrow); break;
            case "ArrowRight": EnqueueInput(ConsoleKey.RightArrow); break;
            case "ArrowUp": EnqueueInput(ConsoleKey.UpArrow); break;
            case "ArrowDown": EnqueueInput(ConsoleKey.DownArrow); break;
            case ".": EnqueueInput(ConsoleKey.OemPeriod); break;
            case "-": EnqueueInput(ConsoleKey.OemMinus); break;
            default:
                if (e.Key.Length is 1)
                {
                    char c = e.Key[0];
                    switch (c)
                    {
                        case >= '0' and <= '9': EnqueueInput(ConsoleKey.D0 + (c - '0')); break;
                        case >= 'a' and <= 'z': EnqueueInput(ConsoleKey.A + (c - 'a')); break;
                        case >= 'A' and <= 'Z': EnqueueInput(ConsoleKey.A + (c - 'A'), shift: true); break;
                    }
                }
                break;
        }
    }

    /// <summary>
    /// The HTML for each row of the console. Only rows that have changed since the last call are rebuilt.
    /// </summary>
    public IReadOnlyList<MarkupString> Rows
    {
        get
        {
            for (int row = 0; row < _rows.Length; row++)
            {
                if (!_dirtyRows[row]) continue;
                _rows[row] = RenderRow(row);
                _dirtyRows[row] = false;
            }
            StateHasChanged = false;
            return _rows;
        }
    }

    private MarkupString RenderRow(int row)
    {
        StringBuilder rowBuilder = new();
        for (int column = 0; column < View.GetLength(1); column++)
        {
            // Every cell must be exactly one element: each row is laid out as a CSS grid,
            // and consecutive bare text would be merged into a single grid item.
            var cell = View[row, column];
            var styles = new List<string>(2);
            if (cell.BackgroundColor is not ConsoleColor.Black) styles.Add($"background-color:{HtmlEncode(cell.BackgroundColor)}");
            if (cell.SpriteColor is not ConsoleColor.White) styles.Add($"color:{HtmlEncode(cell.SpriteColor)}");

            rowBuilder.Append(styles.Count > 0 ? $@"<span style=""{string.Join(';', styles)}"">" : "<span>");
            rowBuilder.Append(HttpUtility.HtmlEncode(cell.Sprite));
            rowBuilder.Append("</span>");
        }
        return (MarkupString)rowBuilder.ToString();
    }

    private static string HtmlEncode(ConsoleColor color) => color switch
    {
        ConsoleColor.Black => "#000000",
        ConsoleColor.White => "#ffffff",
        ConsoleColor.Blue => "#0000ff",
        ConsoleColor.Red => "#ff0000",
        ConsoleColor.Green => "#00ff00",
        ConsoleColor.Yellow => "#ffff00",
        ConsoleColor.Cyan => "#00ffff",
        ConsoleColor.Magenta => "#ff00ff",
        ConsoleColor.Gray => "#808080",
        ConsoleColor.DarkBlue => "#00008b",
        ConsoleColor.DarkRed => "#8b0000",
        ConsoleColor.DarkGreen => "#006400",
        ConsoleColor.DarkYellow => "#8b8000",
        ConsoleColor.DarkCyan => "#008b8b",
        ConsoleColor.DarkMagenta => "#8b008b",
        ConsoleColor.DarkGray => "#a9a9a9",
        _ => throw new NotImplementedException(),
    };
}