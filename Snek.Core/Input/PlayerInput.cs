using Snek.Core.Attributes;

namespace Snek.Core.Input;

/// <summary>
/// The input request that the player has made.
/// </summary>
public enum PlayerInput
{
    [MapToDirection(Direction.North)]
    FaceNorth,

    [MapToDirection(Direction.East)]
    FaceEast,

    [MapToDirection(Direction.South)]
    FaceSouth,

    [MapToDirection(Direction.West)]
    FaceWest,

    /// <summary>
    /// Pauses the game and opens the options menu, or closes the menu and resumes.
    /// </summary>
    TogglePause,

    MenuUp,
    MenuDown,
    MenuLeft,
    MenuRight,
    MenuSelect,

    Replay,

    Quit
}