namespace Snek.Core.Input;

public class InputManager
{
    /// <summary>
    /// A map between input keys an input actions.
    /// </summary>
    private readonly Dictionary<(GameState GameState, ConsoleKey Key), PlayerInput> _KapToActionMap;
    private readonly Dictionary<PlayerInput, IEnumerable<(GameState GameState, ConsoleKey Key)>> _actionToKeyMap;

    private readonly IConsole _console;

    /// <param name="console">The console to read keys from.</param>
    /// <param name="allowQuit">Whether the player can quit. When false, the keys that would quit do nothing.</param>
    public InputManager(IConsole console, bool allowQuit = true)
    {
        _console = console;
        _KapToActionMap = new()
        {
            { (GameState.Playing, ConsoleKey.UpArrow), PlayerInput.FaceNorth },
            { (GameState.Playing, ConsoleKey.W), PlayerInput.FaceNorth },

            { (GameState.Playing, ConsoleKey.LeftArrow), PlayerInput.FaceWest },
            { (GameState.Playing, ConsoleKey.A), PlayerInput.FaceWest },

            { (GameState.Playing, ConsoleKey.DownArrow), PlayerInput.FaceSouth },
            { (GameState.Playing, ConsoleKey.S), PlayerInput.FaceSouth},

            { (GameState.Playing, ConsoleKey.RightArrow), PlayerInput.FaceEast },
            { (GameState.Playing, ConsoleKey.D), PlayerInput.FaceEast},

            { (GameState.Playing, ConsoleKey.Escape), PlayerInput.TogglePause },

            // While paused, the options menu is open
            { (GameState.Paused, ConsoleKey.Escape), PlayerInput.TogglePause },
            { (GameState.Paused, ConsoleKey.UpArrow), PlayerInput.MenuUp },
            { (GameState.Paused, ConsoleKey.W), PlayerInput.MenuUp },
            { (GameState.Paused, ConsoleKey.DownArrow), PlayerInput.MenuDown },
            { (GameState.Paused, ConsoleKey.S), PlayerInput.MenuDown },
            { (GameState.Paused, ConsoleKey.LeftArrow), PlayerInput.MenuLeft },
            { (GameState.Paused, ConsoleKey.A), PlayerInput.MenuLeft },
            { (GameState.Paused, ConsoleKey.RightArrow), PlayerInput.MenuRight },
            { (GameState.Paused, ConsoleKey.D), PlayerInput.MenuRight },
            { (GameState.Paused, ConsoleKey.Enter), PlayerInput.MenuSelect },
            { (GameState.Paused, ConsoleKey.Spacebar), PlayerInput.MenuSelect },

            { (GameState.GameOver, ConsoleKey.R), PlayerInput.Replay },
            { (GameState.GameOver, ConsoleKey.Escape), PlayerInput.Quit },
            { (GameState.Won, ConsoleKey.R), PlayerInput.Replay },
            { (GameState.Won, ConsoleKey.Escape), PlayerInput.Quit },
        };

        if (!allowQuit)
        {
            foreach (var mapping in _KapToActionMap.Where(entry => entry.Value == PlayerInput.Quit).ToList())
            {
                _KapToActionMap.Remove(mapping.Key);
            }
        }

        _actionToKeyMap = [];

        foreach (var entry in _KapToActionMap)
        {
            var action = entry.Value;
            var mapping = entry.Key;

            if (!_actionToKeyMap.TryAdd(action, [mapping]))
            {
                var mappings = _actionToKeyMap[action].Append(mapping);
                _actionToKeyMap[entry.Value] = mappings;
            }
        }
    }

    /// <summary>
    /// Checks if the player has pressed any known key and returns the <see cref="PlayerInput"/> associated with the known key.
    /// If no key was pressed, or an unknown key was pressed, `null` is returned.
    /// </summary>
    public async Task<PlayerInput?> GetInput(GameState currentGameState)
    {
        if (_console.KeyAvailable)
        {
            var keyInfo = await _console.ReadKey(true);

            if (_KapToActionMap.TryGetValue((currentGameState, keyInfo.Key), out var input))
            {
                return input;
            }
        }

        return null;
    }

    public IEnumerable<(GameState GameState, ConsoleKey Key)> GetMappingForInput(PlayerInput input)
    {
        _actionToKeyMap.TryGetValue(input, out var mapping);
        return mapping ?? [];
    }
}