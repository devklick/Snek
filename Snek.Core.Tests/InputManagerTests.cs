using Snek.Core.Input;

namespace Snek.Core.Tests;

public class InputManagerTests
{
    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void Quit_IsOnlyMappedWhenAllowed(bool allowQuit, bool expectMapped)
    {
        var input = new InputManager(new NoKeysConsole(), allowQuit);

        Assert.Equal(expectMapped, input.GetMappingForInput(PlayerInput.Quit).Any());
        Assert.True(input.GetMappingForInput(PlayerInput.Replay).Any());
    }

    private sealed class NoKeysConsole : IConsole
    {
        public ConsoleColor BackgroundColor { get; set; }
        public ConsoleColor ForegroundColor { get; set; }
        public bool CursorVisible { set { } }
        public int WindowWidth => 80;
        public int WindowHeight => 40;
        public bool KeyAvailable => false;
        public bool CanResize => false;
        public int LargestWindowWidth => 80;
        public int LargestWindowHeight => 40;
        public Task SetWindowSize(int width, int height) => Task.CompletedTask;
        public Task SetBufferSize(int width, int height) => Task.CompletedTask;
        public Task SetCursorPosition(int left, int top) => Task.CompletedTask;
        public Task Write(char value) => Task.CompletedTask;
        public Task Clear() => Task.CompletedTask;
        public Task<ConsoleKeyInfo> ReadKey(bool intercept) => throw new InvalidOperationException();
    }
}
