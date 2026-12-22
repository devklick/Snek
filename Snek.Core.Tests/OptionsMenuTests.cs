using Snek.Core.Input;
using Snek.Core.Settings;
using Snek.Core.UI;

namespace Snek.Core.Tests;

public class OptionsMenuTests
{
    private static GameSettings Settings() => new()
    {
        Width = 15,
        Height = 15,
        InitialTicksPerSecond = 8,
        IncreaseSpeedOnEnemyDestroyed = false,
        WallCollisionBehavior = WallCollisionBehavior.GameOver,
        AudioEnabled = true,
        DebugLogging = false,
    };

    private static OptionsMenu Menu(GameSettings? settings = null, int maxWidth = 40, int maxHeight = 40, bool isBrowser = false)
        => new(settings ?? Settings(), maxWidth, maxHeight, isBrowser);

    private static void SelectItem(OptionsMenu menu, string label)
    {
        while (menu.Items[menu.SelectedIndex].Label != label) menu.Handle(PlayerInput.MenuDown);
    }

    [Fact]
    public void Changes_AreMadeToPending_NotToCurrentSettings()
    {
        var settings = Settings();
        var menu = Menu(settings);

        menu.Handle(PlayerInput.MenuRight); // width + 1

        Assert.Equal(16, menu.Pending.Width);
        Assert.Equal(15, settings.Width);
    }

    [Fact]
    public void Navigation_WrapsAround()
    {
        var menu = Menu();

        menu.Handle(PlayerInput.MenuUp);
        Assert.Equal(menu.Items.Count - 1, menu.SelectedIndex);

        menu.Handle(PlayerInput.MenuDown);
        Assert.Equal(0, menu.SelectedIndex);
    }

    [Fact]
    public void Width_IsClampedToMinimumAndMaximum()
    {
        var menu = Menu(maxWidth: 16);

        Assert.Equal(OptionsMenuResult.Redraw, menu.Handle(PlayerInput.MenuRight));
        Assert.Equal(OptionsMenuResult.None, menu.Handle(PlayerInput.MenuRight));
        Assert.Equal(16, menu.Pending.Width);

        for (var i = 0; i < 10; i++) menu.Handle(PlayerInput.MenuLeft);
        Assert.Equal(GameSettings.MinWidth, menu.Pending.Width);
    }

    [Fact]
    public void Height_CannotGoBelowMinimum()
    {
        var menu = Menu();
        SelectItem(menu, "Height");

        for (var i = 0; i < 20; i++) menu.Handle(PlayerInput.MenuLeft);

        Assert.Equal(GameSettings.MinHeight, menu.Pending.Height);
    }

    [Fact]
    public void Enum_CyclesInBothDirections()
    {
        var menu = Menu();
        SelectItem(menu, "Walls");

        menu.Handle(PlayerInput.MenuLeft);
        Assert.Equal(WallCollisionBehavior.Portal, menu.Pending.WallCollisionBehavior);

        menu.Handle(PlayerInput.MenuRight);
        Assert.Equal(WallCollisionBehavior.GameOver, menu.Pending.WallCollisionBehavior);

        menu.Handle(PlayerInput.MenuSelect);
        Assert.Equal(WallCollisionBehavior.Rebound, menu.Pending.WallCollisionBehavior);
    }

    [Fact]
    public void Bool_TogglesOnSelectAndArrows()
    {
        var menu = Menu();
        SelectItem(menu, "Speed up");

        menu.Handle(PlayerInput.MenuSelect);
        Assert.True(menu.Pending.IncreaseSpeedOnEnemyDestroyed);

        menu.Handle(PlayerInput.MenuLeft);
        Assert.False(menu.Pending.IncreaseSpeedOnEnemyDestroyed);
    }

    [Fact]
    public void SizeChange_IsReported_AndRenamesResume()
    {
        var menu = Menu();
        SelectItem(menu, "Resume");
        Assert.False(menu.SizeChanged);

        menu.Handle(PlayerInput.MenuDown); // move off, change the size, come back
        SelectItem(menu, "Height");
        menu.Handle(PlayerInput.MenuRight);

        Assert.True(menu.SizeChanged);
        Assert.Contains(menu.Items, item => item.Label == "Apply & restart");
    }

    [Theory]
    [InlineData("Resume", OptionsMenuResult.Resume)]
    [InlineData("Restart", OptionsMenuResult.Restart)]
    [InlineData("Quit", OptionsMenuResult.Quit)]
    public void Actions_ReturnTheirResult(string label, OptionsMenuResult expected)
    {
        var menu = Menu();
        SelectItem(menu, label);

        Assert.Equal(expected, menu.Handle(PlayerInput.MenuSelect));
    }

    [Fact]
    public void Escape_Resumes()
        => Assert.Equal(OptionsMenuResult.Resume, Menu().Handle(PlayerInput.TogglePause));

    [Fact]
    public void Browser_HidesSoundAndDebugLogging()
    {
        var labels = Menu(isBrowser: true).Items.Select(item => item.Label).ToList();

        Assert.DoesNotContain("Sound", labels);
        Assert.DoesNotContain("Debug log", labels);
        Assert.DoesNotContain("Quit", labels);
        Assert.Contains("Walls", labels);
        Assert.Contains("Restart", labels);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Menu_FitsTheSmallestAllowedGrid(bool isBrowser)
    {
        var settings = Settings();
        settings.Width = GameSettings.MinWidth;
        settings.Height = GameSettings.MinHeight;
        var menu = Menu(settings, isBrowser: isBrowser);

        Assert.True(OptionsMenu.RequiredWidth + 2 <= settings.DisplayWidth, "menu (plus highlight padding) is wider than the smallest grid");
        Assert.True(menu.RequiredHeight <= settings.Height * settings.DisplayHeightMultiplier, "menu is taller than the smallest grid");
    }

    [Fact]
    public void GetCells_CoversTheWholeArea_OnlyWhenIncludingBackground()
    {
        var menu = Menu();
        const int width = 30, height = 15;

        var all = menu.GetCells(width, height, includeBackground: true).ToList();
        var rowsOnly = menu.GetCells(width, height, includeBackground: false).ToList();

        Assert.Equal(width * height, all.Count);
        // There's room for the blank line under the title, so the menu is one row taller than required.
        Assert.Equal(width * (menu.RequiredHeight + 1), rowsOnly.Count);
        Assert.All(all, cell => Assert.InRange(cell.Position.X, 0, width - 1));
        Assert.All(all, cell => Assert.InRange(cell.Position.Y, 0, height - 1));
    }

    [Fact]
    public void GetCells_ShowsTheSelectedValueWithArrows()
    {
        var menu = Menu();
        var text = RenderText(menu, 30, 15);

        Assert.Contains("Width      <    15    >", text);
        Assert.Contains("Height          15     ", text);
    }

    private static string RenderText(OptionsMenu menu, int width, int height)
    {
        var rows = menu.GetCells(width, height, includeBackground: true)
            .GroupBy(cell => cell.Position.Y)
            .OrderBy(group => group.Key)
            .Select(group => new string([.. group.OrderBy(cell => cell.Position.X).Select(cell => cell.Sprite)]));
        return string.Join("\n", rows);
    }
}
