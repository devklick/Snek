using Snek.Core.Input;
using Snek.Core.Settings;

namespace Snek.Core.UI;

/// <summary>
/// What the game should do after the options menu has handled an input.
/// </summary>
public enum OptionsMenuResult
{
    /// <summary>Nothing changed.</summary>
    None,

    /// <summary>The menu changed and needs to be drawn again.</summary>
    Redraw,

    /// <summary>Close the menu, apply the pending settings and carry on playing.</summary>
    Resume,

    /// <summary>Close the menu, apply the pending settings and start a new game.</summary>
    Restart,

    /// <summary>Quit the game.</summary>
    Quit,
}

/// <summary>
/// The options menu shown while the game is paused. Changes are made to <see cref="Pending"/>
/// and are only applied to the game when the menu is closed.
/// </summary>
/// <remarks>
/// This class holds the menu's state and decides what it looks like, but doesn't draw anything itself;
/// <see cref="GetCells"/> returns the cells for the <see cref="Display"/> to draw.
/// </remarks>
public class OptionsMenu
{
    private const string Title = "Options";
    private const int LabelWidth = 10;
    private const int ValueWidth = 8;

    /// <summary>
    /// The width of the menu content: the label, a space, then the value with its arrows, e.g. "Walls      < GameOver >".
    /// </summary>
    private const int ContentWidth = LabelWidth + 1 + 2 + ValueWidth + 2;

    private const ConsoleColor BackgroundColor = ConsoleColor.Black;
    private const ConsoleColor TextColor = ConsoleColor.White;
    private const ConsoleColor SelectedBackgroundColor = ConsoleColor.Gray;
    private const ConsoleColor SelectedTextColor = ConsoleColor.Black;

    private readonly GameSettings _current;
    private readonly List<MenuItem> _settingItems;
    private readonly List<MenuItem> _actionItems;
    private readonly List<MenuItem> _items;

    /// <summary>
    /// A copy of the game settings that the menu changes. Apply it to the game when the menu closes.
    /// </summary>
    public GameSettings Pending { get; }

    public int SelectedIndex { get; private set; }

    public IReadOnlyList<MenuItem> Items => _items;

    /// <summary>
    /// Whether the pending settings change the size of the grid, which needs a new game to apply.
    /// </summary>
    public bool SizeChanged => Pending.Width != _current.Width || Pending.Height != _current.Height;

    /// <param name="current">The settings the game is currently using. These are not modified.</param>
    /// <param name="maxWidth">The largest grid width that will fit on screen.</param>
    /// <param name="maxHeight">The largest grid height that will fit on screen.</param>
    /// <param name="isBrowser">Whether the game is running in a browser, where some settings don't apply.</param>
    public OptionsMenu(GameSettings current, int maxWidth, int maxHeight, bool isBrowser)
    {
        _current = current;
        Pending = current.Clone();

        _settingItems =
        [
            new IntMenuItem("Width", () => Pending.Width, v => Pending.Width = v, GameSettings.MinWidth, maxWidth),
            new IntMenuItem("Height", () => Pending.Height, v => Pending.Height = v, GameSettings.MinHeight, maxHeight),
            new IntMenuItem("Speed", () => Pending.InitialTicksPerSecond, v => Pending.InitialTicksPerSecond = v, GameSettings.MinSpeed, GameSettings.MaxSpeed),
            new BoolMenuItem("Speed up", () => Pending.IncreaseSpeedOnEnemyDestroyed, v => Pending.IncreaseSpeedOnEnemyDestroyed = v),
            new EnumMenuItem<WallCollisionBehavior>("Walls", () => Pending.WallCollisionBehavior, v => Pending.WallCollisionBehavior = v),
        ];

        // There's no audio in the browser, and log files would only be written to the browser's in-memory file system.
        if (!isBrowser)
        {
            _settingItems.Add(new BoolMenuItem("Sound", () => Pending.AudioEnabled, v => Pending.AudioEnabled = v));
            _settingItems.Add(new BoolMenuItem("Debug log", () => Pending.DebugLogging, v => Pending.DebugLogging = v));
        }

        _actionItems =
        [
            new ActionMenuItem(() => SizeChanged ? "Apply & restart" : "Resume", OptionsMenuResult.Resume),
            new ActionMenuItem(() => "Restart", OptionsMenuResult.Restart),
        ];

        // A web page has nothing to quit to: quitting would just leave the game frozen.
        if (!isBrowser)
        {
            _actionItems.Add(new ActionMenuItem(() => "Quit", OptionsMenuResult.Quit));
        }

        _items = [.. _settingItems, .. _actionItems];
    }

    /// <summary>
    /// The number of rows the menu needs, excluding any padding.
    /// </summary>
    public int RequiredHeight => 1 + _settingItems.Count + 1 + _actionItems.Count;

    /// <summary>
    /// The number of columns the menu needs, excluding any padding.
    /// </summary>
    public static int RequiredWidth => ContentWidth;

    public OptionsMenuResult Handle(PlayerInput input)
    {
        var selected = _items[SelectedIndex];
        switch (input)
        {
            case PlayerInput.TogglePause:
                return OptionsMenuResult.Resume;
            case PlayerInput.MenuUp:
                SelectedIndex = (SelectedIndex - 1 + _items.Count) % _items.Count;
                return OptionsMenuResult.Redraw;
            case PlayerInput.MenuDown:
                SelectedIndex = (SelectedIndex + 1) % _items.Count;
                return OptionsMenuResult.Redraw;
            case PlayerInput.MenuLeft:
                return selected.Adjust(-1) ? OptionsMenuResult.Redraw : OptionsMenuResult.None;
            case PlayerInput.MenuRight:
                return selected.Adjust(1) ? OptionsMenuResult.Redraw : OptionsMenuResult.None;
            case PlayerInput.MenuSelect:
                return selected.Select();
            default:
                return OptionsMenuResult.None;
        }
    }

    /// <summary>
    /// Gets the cells that make up the menu, in display positions (they should not be multiplied).
    /// </summary>
    /// <param name="width">The width of the area the menu is drawn in.</param>
    /// <param name="height">The height of the area the menu is drawn in.</param>
    /// <param name="includeBackground">
    /// Whether to include the whole area, or only the rows the menu occupies.
    /// The whole area is needed when the menu is first drawn, to cover the game grid.
    /// After that, only the menu rows change.
    /// </param>
    public IEnumerable<Cell> GetCells(int width, int height, bool includeBackground)
    {
        var lines = GetLines(height);
        var top = (height - lines.Count) / 2;
        var left = (width - ContentWidth) / 2;

        for (var y = 0; y < height; y++)
        {
            var lineIndex = y - top;
            var isMenuRow = lineIndex >= 0 && lineIndex < lines.Count;
            if (!isMenuRow && !includeBackground) continue;

            var (text, selected) = isMenuRow ? lines[lineIndex] : ("", false);

            for (var x = 0; x < width; x++)
            {
                var textIndex = x - left;
                var sprite = textIndex >= 0 && textIndex < text.Length ? text[textIndex] : ' ';

                // Highlight the selected row, with a column of padding either side of the content.
                var highlight = selected && textIndex >= -1 && textIndex <= ContentWidth;

                yield return new Cell(x, y,
                    highlight ? SelectedBackgroundColor : BackgroundColor,
                    highlight ? SelectedTextColor : TextColor,
                    sprite);
            }
        }
    }

    /// <summary>
    /// Gets the lines of text that make up the menu, each padded to <see cref="ContentWidth"/>.
    /// </summary>
    private List<(string text, bool selected)> GetLines(int height)
    {
        // Leave a blank line under the title when there's room.
        var spacious = height >= RequiredHeight + 1;

        var lines = new List<(string, bool)> { (Center(Title, ContentWidth), false) };
        if (spacious) lines.Add(("", false));

        for (var i = 0; i < _settingItems.Count; i++)
        {
            var item = _settingItems[i];
            var selected = _items.IndexOf(item) == SelectedIndex;
            var value = Center(item.Value!, ValueWidth);
            var arrows = selected ? ('<', '>') : (' ', ' ');
            lines.Add(($"{item.Label.PadRight(LabelWidth)} {arrows.Item1} {value} {arrows.Item2}", selected));
        }

        lines.Add(("", false));

        foreach (var item in _actionItems)
        {
            var selected = _items.IndexOf(item) == SelectedIndex;
            lines.Add((Center(item.Label, ContentWidth), selected));
        }

        return lines;
    }

    private static string Center(string text, int width)
    {
        if (text.Length >= width) return text[..width];
        var left = (width - text.Length) / 2;
        return text.PadLeft(left + text.Length).PadRight(width);
    }
}

/// <summary>
/// An entry in the <see cref="OptionsMenu"/>.
/// </summary>
public abstract class MenuItem
{
    public abstract string Label { get; }

    /// <summary>
    /// The value shown next to the label, if this item is a setting.
    /// </summary>
    public virtual string? Value => null;

    /// <summary>
    /// Changes the value by <paramref name="delta"/> steps. Returns whether the value changed.
    /// </summary>
    public virtual bool Adjust(int delta) => false;

    /// <summary>
    /// Handles the item being selected (enter or space).
    /// </summary>
    public virtual OptionsMenuResult Select() => OptionsMenuResult.None;
}

public class IntMenuItem(string label, Func<int> get, Action<int> set, int min, int max) : MenuItem
{
    public override string Label => label;
    public override string Value => get().ToString();
    public int Min => min;
    public int Max => max;

    public override bool Adjust(int delta)
    {
        var current = get();
        var next = Math.Clamp(current + delta, min, max);
        if (next == current) return false;
        set(next);
        return true;
    }
}

public class BoolMenuItem(string label, Func<bool> get, Action<bool> set) : MenuItem
{
    public override string Label => label;
    public override string Value => get() ? "On" : "Off";

    public override bool Adjust(int delta)
    {
        set(!get());
        return true;
    }

    public override OptionsMenuResult Select()
    {
        set(!get());
        return OptionsMenuResult.Redraw;
    }
}

public class EnumMenuItem<TEnum>(string label, Func<TEnum> get, Action<TEnum> set) : MenuItem
    where TEnum : struct, Enum
{
    private static readonly TEnum[] _values = Enum.GetValues<TEnum>();

    public override string Label => label;
    public override string Value => get().ToString();

    public override bool Adjust(int delta)
    {
        var index = Array.IndexOf(_values, get());
        set(_values[(index + delta + _values.Length) % _values.Length]);
        return true;
    }

    public override OptionsMenuResult Select()
    {
        Adjust(1);
        return OptionsMenuResult.Redraw;
    }
}

public class ActionMenuItem(Func<string> label, OptionsMenuResult result) : MenuItem
{
    public override string Label => label();
    public override OptionsMenuResult Select() => result;
}
