using Snek.Core.Events;
using Snek.Core.UI;

namespace Snek.Core;

/// <summary>
/// Service responsible for rendering game information
/// </summary>
public class Display
{
    /// <summary>
    /// The overall width of the display.
    /// </summary>
    private readonly int _width;

    /// <summary>
    /// The overall height of the display.
    /// </summary>
    private readonly int _height;

    private readonly Position _hudOffset = Position.Default;

    /// <summary>
    /// The multiplier to be applied when drawing along the `X` axis. 
    /// </summary>
    /// <example>
    /// When set to `2`, a cell will be drawn twice along the `X` axis.
    /// </example>
    private readonly int _widthMultiplier;

    /// <summary>
    /// The multiplier to be applied when drawing along the `Y` axis. 
    /// </summary>
    /// <example>
    /// When set to `2`, a cell will be drawn twice along the `Y` axis.
    /// </example>
    private readonly int _heightMultiplier;

    /// <summary>
    /// The console that cells are drawn to.
    /// </summary>
    private readonly IConsole _console;

    private readonly GameGrid _grid;
    private readonly Hud? _hud;

    /// <summary>
    /// Guards all drawing. Drawing a cell is several console calls (colours, cursor position, write),
    /// so two draws interleaving would put characters in the wrong place or colour.
    /// Batch draws (overlays, redraws) hold the lock for the whole batch.
    /// </summary>
    private readonly Lock _drawLock = new();

    /// <summary>
    /// Constructs the display and initializes the console by drawing the grid.
    /// </summary>
    /// <param name="gameGrid">The grid that sits behind the display. All cells associated with the grid will be drawn to the display.</param>
    /// <param name="widthMultiplier">The number of times to repeat a cell along the `X` axis when drawing it to the display.</param>
    /// <param name="heightMultiplier">The number of times to repeat a cell along the `Y` axis when drawing it to the display.</param>
    public Display(IConsole console, int width, int height, int widthMultiplier, int heightMultiplier, GameGrid gameGrid, Hud? hud = null)
    {
        _console = console;
        _grid = gameGrid;
        _hud = hud;
        _width = width;
        _height = height;
        _widthMultiplier = widthMultiplier;
        _heightMultiplier = heightMultiplier;

        InitializeConsole();

        if (hud != null) _hudOffset = hud.Offset;

        Redraw();

        gameGrid.CellUpdated += OnGameGridCellUpdated;
        if (hud != null) hud.CellUpdated += OnHudCellUpdated;
    }

    /// <summary>
    /// Stops listening for grid and HUD updates. Call this before replacing the display with a new one.
    /// </summary>
    public void Detach()
    {
        _grid.CellUpdated -= OnGameGridCellUpdated;
        if (_hud != null) _hud.CellUpdated -= OnHudCellUpdated;
    }

    /// <summary>
    /// Redraws everything: the grid (including the player and enemy) and the HUD.
    /// Used to restore the display after something has been drawn over it, such as the options menu.
    /// </summary>
    public void Redraw()
    {
        lock (_drawLock)
        {
            foreach (var cell in _grid.GetRenderedCells()) Draw(cell);
            if (_hud != null)
            {
                foreach (var cell in _hud.Cells) Draw(cell, _hudOffset, true);
            }
        }
    }

    /// <summary>
    /// Draws the specified <paramref name="cells"/> over the top of the grid.
    /// Their positions are display positions, so they are not multiplied.
    /// </summary>
    public void DrawOverlay(IEnumerable<Cell> cells)
    {
        lock (_drawLock)
        {
            foreach (var cell in cells) Draw(cell, null, true);
        }
    }

    /// <summary>
    /// Draws the specified <paramref name="cell"/> to the console.
    /// </summary>
    /// <param name="cell">The data to be drawn</param>
    /// <param name="offset">The position that the cell should be drawn relative to. Defaults to `0,0`</param>
    /// <param name="disableMultipliers">Whether or not multiplication (or rather repetition) of cells should be disabled.</param>
    private void Draw(Cell cell, Position? offset = null, bool disableMultipliers = false)
    {
        lock (_drawLock)
        {
            DrawUnlocked(cell, offset, disableMultipliers);
        }
    }

    private void DrawUnlocked(Cell cell, Position? offset, bool disableMultipliers)
    {
        offset ??= Position.Default;
        var _bgCopy = _console.BackgroundColor;
        var _fgCopy = _console.ForegroundColor;

        _console.BackgroundColor = cell.BackgroundColor;
        _console.ForegroundColor = cell.SpriteColor;

        var heightMultiplier = disableMultipliers ? 1 : _heightMultiplier;
        var widthMultiplier = disableMultipliers ? 1 : _widthMultiplier;

        // the grid cell may take up more than one display cell. 
        for (int r = 0; r < heightMultiplier; r++)
        {
            for (int c = 0; c < widthMultiplier; c++)
            {
                var x = (cell.Position.X * widthMultiplier) + c + offset.Value.X;
                var y = (cell.Position.Y * heightMultiplier) + r + offset.Value.Y;
                _console.SetCursorPosition(x, y);
                _console.Write(cell.Sprite);
            }
        }

        _console.BackgroundColor = _bgCopy;
        _console.ForegroundColor = _fgCopy;
    }

    /// <summary>
    /// Handles cells that have been updated on the grid, drawing them to the console.
    /// </summary>
    private void OnGameGridCellUpdated(object? sender, CellUpdatedEventArgs e)
        => Draw(e.Cell, null, e.PreserveExact);

    /// <summary>
    /// Handles cells on the HUD that have been updated, drawing them to the console.
    /// </summary>
    private void OnHudCellUpdated(object? sender, CellUpdatedEventArgs e)
        => Draw(e.Cell, _hudOffset, e.PreserveExact);

    /// <summary>
    /// Initializes the console dimensions, if possible. 
    /// Otherwise, verifies that the current console dimensions will support the game size.
    /// </summary>
    private void InitializeConsole()
    {
        _console.Clear();

        if (_console.CanResize)
        {
            InitializeResizableConsole();
        }
        else
        {
            InitializeFixedSizeConsole();
        }
        _console.CursorVisible = false;
    }

    private void InitializeResizableConsole()
    {
        // Some consoles (Windows, the web console) let us control their size at runtime,
        // so lets set the dimensions based on the size of the game.

        // We add 1 to the buffer and window height to accommodate for overflow.
        _console.SetWindowSize(_width, _height + 1);
        _console.SetBufferSize(_width, _height + 1);
    }

    private void InitializeFixedSizeConsole()
    {
        // Otherwise we cant control the console size.
        // Instead, verify that its size will support the game dimensions and throw an error if not.
        var badWidth = _console.WindowWidth < _width;
        var badHeight = _console.WindowHeight < _height;

        if (badWidth || badHeight)
        {
            var axes = badWidth && badHeight ? "width and height" : badWidth ? "width" : "height";
            throw new NotSupportedException($"The console dimensions are too small to support the game size. Try increasing the console {axes}.");
        }
    }
}