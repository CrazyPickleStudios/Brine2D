using FluentAssertions;
using Brine2D.Core;

namespace Brine2D.Tests.Core;

public class CooldownTests
{
    [Fact]
    public void Constructor_NegativeDuration_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new Cooldown(-0.1f));
    }

    [Fact]
    public void NewCooldown_IsReady()
    {
        var cooldown = new Cooldown(1f);

        cooldown.IsReady.Should().BeTrue();
        cooldown.Remaining.Should().Be(0f);
        cooldown.Progress.Should().Be(1f);
    }

    [Fact]
    public void TryUse_WhenReady_StartsCooldownAndReturnsTrue()
    {
        var cooldown = new Cooldown(1f);

        cooldown.TryUse().Should().BeTrue();

        cooldown.IsReady.Should().BeFalse();
        cooldown.Remaining.Should().Be(1f);
        cooldown.Progress.Should().Be(0f);
    }

    [Fact]
    public void TryUse_WhileCoolingDown_ReturnsFalseAndDoesNotRestart()
    {
        var cooldown = new Cooldown(1f);
        cooldown.TryUse();
        cooldown.Update(0.4f);

        cooldown.TryUse().Should().BeFalse();

        cooldown.Remaining.Should().BeApproximately(0.6f, 1e-5f);
    }

    [Fact]
    public void Update_CountsDownToReady()
    {
        var cooldown = new Cooldown(1f);
        cooldown.TryUse();

        cooldown.Update(0.5f);
        cooldown.Progress.Should().BeApproximately(0.5f, 1e-5f);
        cooldown.IsReady.Should().BeFalse();

        cooldown.Update(0.75f);
        cooldown.IsReady.Should().BeTrue();
        cooldown.Remaining.Should().Be(0f);
        cooldown.TryUse().Should().BeTrue();
    }

    [Fact]
    public void Update_GameTime_UsesElapsedSeconds()
    {
        var cooldown = new Cooldown(1f);
        cooldown.TryUse();

        cooldown.Update(new GameTime(TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(1)));

        cooldown.IsReady.Should().BeTrue();
    }

    [Fact]
    public void Reset_MakesReadyImmediately()
    {
        var cooldown = new Cooldown(5f);
        cooldown.TryUse();

        cooldown.Reset();

        cooldown.IsReady.Should().BeTrue();
    }

    [Fact]
    public void ZeroDuration_IsAlwaysReady()
    {
        var cooldown = new Cooldown(0f);

        cooldown.TryUse().Should().BeTrue();
        cooldown.TryUse().Should().BeTrue();
        cooldown.Progress.Should().Be(1f);
    }

    [Fact]
    public void Duration_Negative_Throws()
    {
        var cooldown = new Cooldown(1f);

        Assert.Throws<ArgumentOutOfRangeException>(() => cooldown.Duration = -1f);
    }
}
