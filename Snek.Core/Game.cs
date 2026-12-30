using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using Snek.Core.Audio;
using Snek.Core.Entities;
using Snek.Core.Events;
using Snek.Core.Extensions;
using Snek.Core.Infrastructure;
using Snek.Core.Input;
using Snek.Core.Settings;
using Snek.Core.UI;

namespace Snek.Core;

/// <summary>
/// The service responsible for initializing orchestrating the game.
/// </summary>
public class Game
{
    // The grid, HUD and display are rebuilt when the grid size changes, so they can't be readonly.
    private GameGrid _grid;
    private Player _player;
    private Display _display;
    private Hud _hud;
    private readonly IConsole _console;
    private readonly InputManager _input;
    private GamePlayTimer _timer;
    private Enemy? _enemy;
    private GameState _gameState;

    private int _ticksPerSecond;
    private int _score = 0;
    private event ScoreUpdatedEventHandler? ScoreUpdated;
    private event GameStateUpdatedEventHandler? GameStateUpdated;
    private int Delay => (int)((float)1 / _ticksPerSecond * 1000);
    private readonly GameSettings _settings;
    private readonly AudioManager _audio;
    private readonly FileLogger _logger;
    private readonly Func<Task>? _afterLoop;

    /// <summary>
    /// How often to check for input when waiting on the player (in the options menu, or after the game is over).
    /// </summary>
    private const int InputPollDelayMs = 15;

    /// <summary>
    /// Set when settings that change the grid size have been applied, so the next restart rebuilds the board.
    /// </summary>
    private bool _rebuildRequired;

    /// <summary>
    /// How a loop ended, so <see cref="Play"/> knows what to do next.
    /// </summary>
    private enum LoopOutcome
    {
        /// <summary>Carry on with the current game.</summary>
        Continue,

        /// <summary>The game has been won or lost.</summary>
        Over,

        /// <summary>Start a new game.</summary>
        Restart,

        /// <summary>Stop playing.</summary>
        Quit,
    }

    public Game(GameSettings settings, IConsole console, Func<Task>? afterLoop = null)
    {
        _settings = settings;
        _logger = new FileLogger(_settings.DebugLogging);
        _logger.LogInfo(nameof(Initialize), "Setting up game", _settings);

        _audio = new AudioManager(settings.AudioEnabled);
        _ticksPerSecond = _settings.InitialTicksPerSecond;

        _timer = new GamePlayTimer();

        _console = console;
        // A web page has nothing to quit to, so quitting is only possible outside the browser.
        _input = new(console, allowQuit: !OperatingSystem.IsBrowser());

        BuildBoard();

        _afterLoop = afterLoop;

        // Finally, we initialize the various game components that get re-initialized on replay.
        Initialize();
    }

    /// <summary>
    /// Creates the grid, HUD and display for the current settings, replacing any that already exist.
    /// </summary>
    [MemberNotNull(nameof(_grid), nameof(_hud), nameof(_display))]
    private void BuildBoard()
    {
        // Disconnect the old board, if there is one, so it stops drawing.
        // The HUD is the only thing subscribed to these events.
        _display?.Detach();
        ScoreUpdated = null;
        GameStateUpdated = null;
        _timer.Updated = null;

        // The order of operations is important here.
        // The grid has to be created first
        _grid = new(_settings.Width, _settings.Height);

        // The HUD is drawn below the game grid, and it's cells do not get multiplied. 
        // However we want it's width to the the same as the multiplied grid width.
        // The idea of passing in event's as references isnt great, but it gets the job done.
        _hud = new Hud(_settings.HudWidth, _settings.HudHeight, new Position(0, _grid.Height), _input, ref ScoreUpdated, ref _timer, ref GameStateUpdated);

        // Next, the display needs to be created, so it knows about and draws the grid and HUD
        _display = new(_console, _settings.DisplayWidth, _settings.DisplayHeight, _settings.DisplayWidthMultiplier, _settings.DisplayHeightMultiplier, _grid, _hud);
    }

    /// <summary>
    /// Starts game play and carries out the game logic. 
    /// This method will not return until the player quits.
    /// </summary>
    public async Task Play()
    {
        while (true)
        {
            var outcome = await GameLoop();

            if (outcome == LoopOutcome.Over)
            {
                outcome = await ReplayLoop();
            }

            if (outcome == LoopOutcome.Quit)
            {
                SetGameState(GameState.Exiting);
                return;
            }

            Restart();
        }
    }

    /// <summary>
    /// Starts a new game, rebuilding the board first if the grid size has changed.
    /// </summary>
    private void Restart()
    {
        _logger.LogInfo(GetLogEventType(), "Restarting", _rebuildRequired);
        if (_rebuildRequired)
        {
            BuildBoard();
            _rebuildRequired = false;
        }
        Initialize(true);
    }

    [MemberNotNull(nameof(_player)), MemberNotNull(nameof(_enemy))]
    private void Initialize(bool initLogs = false)
    {
        if (initLogs) _logger.Initialize();

        _grid.Reset();
        _hud.Reset();

        // Since we've got the display configured and rendered, we can trigger the update of the various info that gets drawn to the HUD.
        SetGameState(GameState.Initializing);
        SetScore(0);
        _timer.Reset();

        // Next, the player needs to be created an added to the grid.
        // Doing so will update the display with the player cells.
        InitializePlayer();

        // Now we can check all available positions, determine where the enemy should be positioned,
        // And add the enemy to the grid. Doing so will update the display with the enemy cell.
        InitializeEnemy();

        _ticksPerSecond = _settings.InitialTicksPerSecond;
    }

    [MemberNotNull(nameof(_player))]
    private void InitializePlayer()
    {
        _player = new(_logger, new Position(_settings.Width / 2, _settings.Height / 2));
        _logger.LogInfo(GetLogEventType(), "Adding player to grid", _player);
        _grid.Add(_player);
    }

    private async Task<LoopOutcome> GameLoop()
    {
        SetGameState(GameState.Playing);

        while (true)
        {
            _logger.LogInfo(GetLogEventType(), "Begin wait", Delay);
            await Task.Delay(Delay);
            _logger.LogInfo(GetLogEventType(), "End wait");

            var input = await _input.GetInput(_gameState);

            if (input != null)
            {
                _logger.LogInfo(GetLogEventType(), $"Player input captured", input);
            }

            if (input == PlayerInput.TogglePause)
            {
                var outcome = await OptionsLoop();
                if (outcome != LoopOutcome.Continue) return outcome;
                continue;
            }

            if (input.HasValue && input.Value.IsDirection(out var direction))
            {
                HandleChangeDirection(direction!.Value);
            }

            await Tick();
            _timer.Poll();
            await AfterLoop();

            if (_gameState.IsOver) return LoopOutcome.Over;
        }
    }

    /// <summary>
    /// Pauses the game and shows the options menu until the player closes it.
    /// </summary>
    private async Task<LoopOutcome> OptionsLoop()
    {
        SetGameState(GameState.Paused);

        var (maxWidth, maxHeight) = GetMaxGridSize();
        var menu = new OptionsMenu(_settings, maxWidth, maxHeight, OperatingSystem.IsBrowser());

        DrawMenu(menu, includeBackground: true);
        await AfterLoop();

        while (true)
        {
            var input = await _input.GetInput(_gameState);
            if (input == null)
            {
                await Task.Delay(InputPollDelayMs);
                continue;
            }

            _logger.LogInfo(GetLogEventType(), "Options menu input captured", input);

            switch (menu.Handle(input.Value))
            {
                case OptionsMenuResult.Redraw:
                    DrawMenu(menu, includeBackground: false);
                    await AfterLoop();
                    break;

                case OptionsMenuResult.Resume:
                    // A new grid size needs a new game. ApplySettings records that in _rebuildRequired
                    // (menu.SizeChanged can't be used afterwards, as the settings it compares against now match).
                    ApplySettings(menu);
                    if (_rebuildRequired) return LoopOutcome.Restart;

                    _display.Redraw();
                    SetGameState(GameState.Playing);
                    await AfterLoop();
                    return LoopOutcome.Continue;

                case OptionsMenuResult.Restart:
                    ApplySettings(menu);
                    return LoopOutcome.Restart;

                case OptionsMenuResult.Quit:
                    return LoopOutcome.Quit;
            }
        }
    }

    private void DrawMenu(OptionsMenu menu, bool includeBackground)
        => _display.DrawOverlay(menu.GetCells(_settings.DisplayWidth, _settings.Height * _settings.DisplayHeightMultiplier, includeBackground));

    /// <summary>
    /// Applies the settings chosen in the options menu to the game.
    /// Grid size changes only take effect when the game restarts.
    /// </summary>
    private void ApplySettings(OptionsMenu menu)
    {
        var speedChanged = menu.Pending.InitialTicksPerSecond != _settings.InitialTicksPerSecond;
        var sizeChanged = menu.SizeChanged;

        // Copy into the existing settings object rather than replacing it,
        // so the host (e.g. the web page) still holds the settings the game is using.
        _settings.CopyFrom(menu.Pending);

        _audio.Enabled = _settings.AudioEnabled;
        _logger.Enabled = _settings.DebugLogging;

        // A new speed takes effect straight away.
        if (speedChanged) _ticksPerSecond = _settings.InitialTicksPerSecond;

        if (sizeChanged) _rebuildRequired = true;

        _logger.LogInfo(GetLogEventType(), "Settings applied", _settings);
    }

    /// <summary>
    /// Works out the largest grid that will fit in the console, so the options menu doesn't offer sizes that won't fit.
    /// </summary>
    private (int maxWidth, int maxHeight) GetMaxGridSize()
    {
        // The display adds an extra row on consoles it resizes, to allow for overflow.
        var overflowRows = _console.CanResize ? 1 : 0;

        var maxWidth = _console.LargestWindowWidth / _settings.DisplayWidthMultiplier;
        var maxHeight = (_console.LargestWindowHeight - _settings.HudHeight - overflowRows) / _settings.DisplayHeightMultiplier;

        // Never offer less than the current size (which we know fits), or more than the overall maximum.
        return (
            Math.Min(GameSettings.MaxWidth, Math.Max(maxWidth, _settings.Width)),
            Math.Min(GameSettings.MaxHeight, Math.Max(maxHeight, _settings.Height)));
    }

    private async Task<LoopOutcome> ReplayLoop()
    {
        while (true)
        {
            var input = await _input.GetInput(_gameState);

            if (input != null)
            {
                _logger.LogInfo(GetLogEventType(), "Player input captured", input);
            }

            if (input == PlayerInput.Replay)
            {
                _logger.LogInfo(GetLogEventType(), "Initializing replay");
                return LoopOutcome.Restart;
            }
            else if (input == PlayerInput.Quit)
            {
                return LoopOutcome.Quit;
            }
            await Task.Delay(InputPollDelayMs);
        }
    }

    private Task AfterLoop() => _afterLoop?.Invoke() ?? Task.CompletedTask;

    /// <summary>
    /// Handles the players request to turn and face the specified <paramref name="direction"/>.
    /// </summary>
    /// <remarks>
    /// Note that the player can not turn to face *any* direction. 
    /// For example, the cannot face the direction opposite the direction they are currently facing.
    /// </remarks>
    /// <param name="direction">The direction the player wants to face</param>
    private void HandleChangeDirection(Direction direction)
    {
        _logger.LogInfo(GetLogEventType(), "Checking if player can change direction", direction, _player);

        if (!_player.CanFace(direction))
        {
            _logger.LogInfo(GetLogEventType(), "Can not face direction", direction);
            return;
        }

        _grid.SetPlayerFacing(direction);

        _logger.LogInfo(GetLogEventType(), $"Player direction changed", direction);

        _audio.PlayPlayerMovedSound();
    }

    /// <summary>
    /// Performs a single cycle of the game logic, checking:
    /// <list type="bullet">
    ///     <item>Player out of bounds</item>
    ///     <item>Player collided with self</item>
    ///     <item>Player destroyed enemy</item>
    /// </list>
    /// </summary>
    private async Task Tick()
    {
        var nextHeadPosition = _player.NextHeadPosition();
        _logger.LogInfo(GetLogEventType(), "Next head position determined", nextHeadPosition);

        if (!_grid.IsInBounds(nextHeadPosition))
        {
            _logger.LogInfo(GetLogEventType(), "Next head position is out of bounds");
            HandleWallCollision(nextHeadPosition);
            return;
        }

        if (_player.IsOccupyingPosition(nextHeadPosition, true))
        {
            _logger.LogInfo(GetLogEventType(), "Player collided with self");
            _audio.PlayPlayerDestroyedSound();
            SetGameState(GameState.GameOver);
            return;
        }

        var oldTailPosition = _grid.MovePlayer(nextHeadPosition);

        if (EnemyDestroyed())
        {
            _logger.LogInfo(GetLogEventType(), "Enemy destroyed");
            HandleEnemyDestroyed(oldTailPosition);
        }

        await Task.CompletedTask;
    }

    private void HandleWallCollision(Position nextHeadPosition)
    {
        switch (_settings.WallCollisionBehavior)
        {
            case WallCollisionBehavior.Rebound:
                _logger.LogInfo(GetLogEventType(), "Rebounding off wall");
                _grid.ReversePlayer();
                break;
            case WallCollisionBehavior.Portal:
                _grid.PortalPlayer(nextHeadPosition);
                _logger.LogInfo(GetLogEventType(), "Portalling through wall");
                break;

            case WallCollisionBehavior.GameOver:
            default:
                _logger.LogInfo(GetLogEventType(), "Crashed into wall");
                SetGameState(GameState.GameOver);
                break;
        }
    }

    /// <summary>
    /// Determines whether or not the player has destroyed the current enemy.
    /// </summary>
    private bool EnemyDestroyed()
        => _enemy != null && _player.Head.Position == _enemy.Cell.Position;

    /// <summary>
    /// Handles the functionality that needs to be executed when the player destroys an enemy.
    /// </summary>
    private void HandleEnemyDestroyed(Position oldTailPosition)
    {
        _enemy = null;
        _grid.Add(_enemy);
        _grid.ExtendPlayerTail(oldTailPosition);
        _audio.PlayEnemyEatenSound();

        SetScore(_score + 1);

        if (_settings.IncreaseSpeedOnEnemyDestroyed)
        {
            _ticksPerSecond++;
            _logger.LogInfo(GetLogEventType(), $"Speed increased to {_ticksPerSecond} ticks per second");
        }

        InitializeEnemy();
    }

    [MemberNotNull(nameof(_enemy))]
    private void InitializeEnemy()
    {
        if (_grid.AvailablePositions.Any())
        {
            var newPosition = _grid.GetRandomAvailablePosition();
            _logger.LogInfo(GetLogEventType(), $"New enemy being placed at {newPosition}");
            _enemy = new(newPosition);
            _grid.Add(_enemy);
        }
        else
        {
            _logger.LogInfo(GetLogEventType(), "Snake takes up 100% of the grid");
            SetGameState(GameState.Won);
            _enemy = new(Position.Default);
        }
    }

    /// <summary>
    /// Sets the current score, firing an update event.
    /// </summary>
    /// <param name="score">The new score value</param>
    private void SetScore(int score)
    {
        _score = score;
        ScoreUpdated?.Invoke(this, new ScoreUpdatedEventArgs(score));
        _logger.LogInfo(GetLogEventType(), $"Score updated", _score);
    }

    /// <summary>
    /// Sets the game state, taking care of starting/stopping the timer and firing an update event.
    /// </summary>
    /// <param name="state">The new game state</param>
    private void SetGameState(GameState state)
    {
        switch (state)
        {
            case GameState.GameOver:
            case GameState.Paused:
            case GameState.Won:
                _timer.Stop();
                break;
            case GameState.Playing:
                _timer.Start();
                break;
        }
        _gameState = state;
        _logger.LogInfo(GetLogEventType(), $"Game state updated", _gameState);
        GameStateUpdated?.Invoke(this, new(_gameState));
    }

    private string GetLogEventType([CallerMemberName] string memberName = "")
        => $"{nameof(Game)}.{memberName}";
}