using System.Linq.Expressions;
using System.Diagnostics.CodeAnalysis;
using System.ComponentModel;

namespace Snek.Core.Settings;

public class GameSettings
{
    // Size limits shared by the CLI args and the in-game options menu.
    // The minimums are what the HUD and the options menu need to fit on screen.
    public const int MinWidth = 13;
    public const int MaxWidth = 80;
    public const int MinHeight = 12;
    public const int MaxHeight = 80;
    public const int MinSpeed = 1;
    public const int MaxSpeed = 50;

    /// <summary>
    /// Creates a new instance populated with the default settings.
    /// A fresh instance is returned on every access, so callers can modify it without affecting anyone else.
    /// </summary>
    public static GameSettings Default => new()
    {
        Width = 15,
        Height = 15,
        InitialTicksPerSecond = 8,
        IncreaseSpeedOnEnemyDestroyed = false,
        WallCollisionBehavior = WallCollisionBehavior.GameOver,
        AudioEnabled = true,
        DebugLogging = false,
    };

    [Description("The number of cells along the horizontal axis")]
    public int Width { get; set; }

    [Description("The number of cells along the vertical axis")]
    public int Height { get; set; }

    [Description("The starting number of times per second the snake will move")]
    public int InitialTicksPerSecond { get; set; }

    [Description("Whether or not the snake should get faster every time it destroys an enemy")]
    public bool IncreaseSpeedOnEnemyDestroyed { get; set; }

    [Description("How the game should behave when the snake collides with a wall")]
    public WallCollisionBehavior WallCollisionBehavior { get; set; }

    [Description("Whether or not to log events to file")]
    public bool DebugLogging { get; set; }

    [Description("Whether or not sound effects should play")]
    public bool AudioEnabled { get; set; }
    public int DisplayWidthMultiplier { get; set; } = 2;
    public int DisplayHeightMultiplier { get; set; } = 1;
    public int DisplayWidth => DisplayWidthMultiplier * Width;
    public int DisplayHeight => (DisplayHeightMultiplier * Height) + HudHeight;
    public int HudWidth => DisplayWidth;
    public int HudHeight => DisplayHeightMultiplier * 5;

    /// <summary>
    /// Creates an independent copy of these settings.
    /// </summary>
    public GameSettings Clone() => (GameSettings)MemberwiseClone();

    /// <summary>
    /// Overwrites these settings with the values from <paramref name="other"/>.
    /// Used to apply changes in place, so anyone holding a reference to this instance sees them.
    /// </summary>
    public void CopyFrom(GameSettings other)
    {
        Width = other.Width;
        Height = other.Height;
        InitialTicksPerSecond = other.InitialTicksPerSecond;
        IncreaseSpeedOnEnemyDestroyed = other.IncreaseSpeedOnEnemyDestroyed;
        WallCollisionBehavior = other.WallCollisionBehavior;
        DebugLogging = other.DebugLogging;
        AudioEnabled = other.AudioEnabled;
        DisplayWidthMultiplier = other.DisplayWidthMultiplier;
        DisplayHeightMultiplier = other.DisplayHeightMultiplier;
    }

    public override string ToString()
    {
        var parts = new[]
        {
            GetProp(x => x.Width),
            GetProp(x => x.Height),
            GetProp(x => x.InitialTicksPerSecond),
            GetProp(x => x.IncreaseSpeedOnEnemyDestroyed),
            GetProp(x => x.WallCollisionBehavior),
            GetProp(x => x.AudioEnabled),
            GetProp(x => x.DisplayWidthMultiplier),
            GetProp(x => x.DisplayHeightMultiplier),
            GetProp(x => x.DisplayWidth),
            GetProp(x => x.DisplayHeight),
            GetProp(x => x.HudWidth),
            GetProp(x => x.HudHeight),
        };
        return string.Join(",", parts);
    }

    private string GetProp(Expression<Func<GameSettings, object>> exp)
    {
        var name = exp.Body switch
        {
            MemberExpression m => GetMemberName(m),
            UnaryExpression u => GetMemberName(u),
            _ => throw CannotGetMember(exp)
        };

        var value = exp.Compile().Invoke(this);
        return $"{name}={value}";
    }

    private static string GetMemberName(MemberExpression exp)
        => exp.Member.Name;
    private static string GetMemberName(UnaryExpression exp) => exp.Operand switch
    {
        MemberExpression m => GetMemberName(m),
        _ => throw CannotGetMember(exp)
    };

    [DoesNotReturn]
    private static Exception CannotGetMember(Expression exp)
        => throw new NotImplementedException($"Cannot get member name from a ${exp.GetType().Name}");
}