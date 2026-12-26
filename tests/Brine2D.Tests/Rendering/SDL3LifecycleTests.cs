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
}
