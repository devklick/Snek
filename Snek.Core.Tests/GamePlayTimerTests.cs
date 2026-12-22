namespace Snek.Core.Tests;

public class GamePlayTimerTests
{
    [Fact]
    public void Reset_ReportsZero()
    {
        var timer = new GamePlayTimer();
        TimeSpan? reported = null;
        timer.Updated = (_, e) => reported = e.Elapsed;

        timer.Reset();

        Assert.Equal(TimeSpan.Zero, reported);
    }

    [Fact]
    public void Poll_OnlyReportsWhenTheSecondChanges()
    {
        var timer = new GamePlayTimer();
        var reports = 0;
        timer.Reset();
        timer.Updated = (_, _) => reports++;

        timer.Start();
        timer.Poll();
        timer.Poll();

        Assert.Equal(0, reports);
    }

    [Fact]
    public async Task Stop_StopsTheClock()
    {
        var timer = new GamePlayTimer();
        TimeSpan? reported = null;
        timer.Reset();
        timer.Updated = (_, e) => reported = e.Elapsed;

        timer.Start();
        timer.Stop();
        await Task.Delay(1100);
        timer.Poll();

        Assert.Null(reported);
    }
}
