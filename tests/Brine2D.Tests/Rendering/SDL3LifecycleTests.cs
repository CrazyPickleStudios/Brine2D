using Brine2D.Rendering;
using Microsoft.Extensions.Logging.Abstractions;

namespace Brine2D.Tests.Rendering;

public sealed class SDL3LifecycleTests : IDisposable
{
    public SDL3LifecycleTests()
    {
        SDL3.SDL.ResetHint(SDL3Lifecycle.ImeImplementedUiHint);
    }

    public void Dispose()
    {
        SDL3.SDL.ResetHint(SDL3Lifecycle.ImeImplementedUiHint);
    }

    [Fact]
    public void ApplyImeHint_DefaultOptions_RequestsInlineComposition()
    {
        new SDL3Lifecycle(NullLogger<SDL3Lifecycle>.Instance).ApplyImeHint();

        Assert.Equal("composition", SDL3.SDL.GetHint(SDL3Lifecycle.ImeImplementedUiHint));
    }

    [Fact]
    public void ApplyImeHint_InlineCompositionEnabled_RequestsInlineComposition()
    {
        var options = new RenderingOptions { InlineImeComposition = true };

        new SDL3Lifecycle(NullLogger<SDL3Lifecycle>.Instance, options).ApplyImeHint();

        Assert.Equal("composition", SDL3.SDL.GetHint(SDL3Lifecycle.ImeImplementedUiHint));
    }

    [Fact]
    public void ApplyImeHint_InlineCompositionDisabled_LeavesTheHintUnset()
    {
        var options = new RenderingOptions { InlineImeComposition = false };

        new SDL3Lifecycle(NullLogger<SDL3Lifecycle>.Instance, options).ApplyImeHint();

        Assert.True(string.IsNullOrEmpty(SDL3.SDL.GetHint(SDL3Lifecycle.ImeImplementedUiHint)));
    }

    [Theory]
    [InlineData(SDL3.SDL.InitFlags.Video)]
    [InlineData(SDL3.SDL.InitFlags.Events)]
    [InlineData(SDL3.SDL.InitFlags.Audio)]
    [InlineData(SDL3.SDL.InitFlags.Gamepad)]
    public void InitFlags_IncludesEverySubsystemTheEngineUses(SDL3.SDL.InitFlags required)
    {
        Assert.True(SDL3Lifecycle.InitFlags.HasFlag(required));
    }
}
