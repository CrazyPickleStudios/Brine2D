using FluentAssertions;
using Brine2D.Core;

namespace Brine2D.Tests.Core;

public class GameTimerTests
{
    [Fact]
    public void Constructor_NonPositiveDuration_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new GameTimer(0f));
        Assert.Throws<ArgumentOutOfRangeException>(() => new GameTimer(-1f));
    }

    [Fact]
    public void NewTimer_IsRunningWithFullRemaining()
    {
        var timer = new GameTimer(2f);

        timer.IsRunning.Should().BeTrue();
        timer.IsFinished.Should().BeFalse();
        timer.Remaining.Should().Be(2f);
        timer.Progress.Should().Be(0f);
    }

    [Fact]
    public void Update_OneShot_FiresOnceThenStops()
    {
        var timer = new GameTimer(1f);

        timer.Update(0.5f).Should().Be(0);
        timer.Progress.Should().BeApproximately(0.5f, 1e-5f);
        timer.Update(0.6f).Should().Be(1);
        timer.IsFinished.Should().BeTrue();
        timer.IsRunning.Should().BeFalse();
        timer.Remaining.Should().Be(0f);
        timer.Progress.Should().Be(1f);
        timer.Update(5f).Should().Be(0);
    }

    [Fact]
    public void Update_Repeating_CarriesOverflowIntoNextCycle()
    {
        var timer = new GameTimer(1f, repeating: true);

        timer.Update(1.25f).Should().Be(1);

        timer.Elapsed.Should().BeApproximately(0.25f, 1e-5f);
        timer.IsRunning.Should().BeTrue();
        timer.IsFinished.Should().BeFalse();
    }

    [Fact]
    public void Update_RepeatingLongFrame_ReportsEveryCompletedCycle()
    {
        var timer = new GameTimer(0.5f, repeating: true);

        timer.Update(1.75f).Should().Be(3);

        timer.Elapsed.Should().BeApproximately(0.25f, 1e-5f);
    }

    [Fact]
    public void Update_NonPositiveDelta_DoesNothing()
    {
        var timer = new GameTimer(1f);

        timer.Update(0f).Should().Be(0);
        timer.Update(-1f).Should().Be(0);

        timer.Elapsed.Should().Be(0f);
    }

    [Fact]
    public void Update_GameTime_UsesElapsedSeconds()
    {
        var timer = new GameTimer(1f);

        var fired = timer.Update(new GameTime(TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(1)));

        fired.Should().Be(1);
    }

    [Fact]
    public void Pause_StopsAdvancingUntilResumed()
    {
        var timer = new GameTimer(1f);
        timer.Update(0.4f);

        timer.Pause();
        timer.Update(10f).Should().Be(0);
        timer.Elapsed.Should().BeApproximately(0.4f, 1e-5f);

        timer.Resume();
        timer.Update(0.7f).Should().Be(1);
    }

    [Fact]
    public void Resume_FinishedOneShot_StaysFinished()
    {
        var timer = new GameTimer(1f);
        timer.Update(2f);

        timer.Resume();

        timer.IsRunning.Should().BeFalse();
        timer.IsFinished.Should().BeTrue();
    }

    [Fact]
    public void Restart_ResetsFinishedTimerAndRunsAgain()
    {
        var timer = new GameTimer(1f);
        timer.Update(2f);

        timer.Restart();

        timer.IsFinished.Should().BeFalse();
        timer.IsRunning.Should().BeTrue();
        timer.Elapsed.Should().Be(0f);
        timer.Update(1f).Should().Be(1);
    }

    [Fact]
    public void Restart_WithDuration_ChangesCycleLength()
    {
        var timer = new GameTimer(1f);
        timer.Update(0.5f);

        timer.Restart(3f);

        timer.Duration.Should().Be(3f);
        timer.Elapsed.Should().Be(0f);
    }
}
