namespace Snek.Core;

public interface IConsole
{
    public ConsoleColor BackgroundColor { get; set; }
    public ConsoleColor ForegroundColor { get; set; }
    public bool CursorVisible { set; }
    public int WindowWidth { get; }
    public int WindowHeight { get; }
    public bool KeyAvailable { get; }

    /// <summary>
    /// Whether the game can resize the window to fit the game, via <see cref="SetWindowSize"/>.
    /// When false, the window must already be big enough.
    /// </summary>
    public bool CanResize { get; }

    /// <summary>
    /// The largest width the window can be. When <see cref="CanResize"/> is false, this is the current width.
    /// </summary>
    public int LargestWindowWidth { get; }

    /// <summary>
    /// The largest height the window can be. When <see cref="CanResize"/> is false, this is the current height.
    /// </summary>
    public int LargestWindowHeight { get; }
    public Task SetWindowSize(int width, int height);
    public Task SetBufferSize(int width, int height);
    public Task SetCursorPosition(int left, int top);
    public Task Write(char value);
    public Task Clear();
    public Task<ConsoleKeyInfo> ReadKey(bool intercept);
}