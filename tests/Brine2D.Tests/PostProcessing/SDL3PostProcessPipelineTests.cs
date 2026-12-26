using Brine2D.Rendering;
using Brine2D.Rendering.PostProcessing;
using Brine2D.Rendering.SDL.PostProcessing;
using Brine2D.Rendering.SDL.PostProcessing.Effects;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace Brine2D.Tests.PostProcessing;

public class SDL3PostProcessPipelineTests
{
    private static readonly nint Main = 100;
    private static readonly nint PingPong = 200;

    private static SDL3PostProcessPipeline CreatePipeline(params IPostProcessEffect[] effects)
    {
        var services = new ServiceCollection();
        foreach (var effect in effects)
            services.AddSingleton(effect);

        return new SDL3PostProcessPipeline(services.BuildServiceProvider());
    }

    [Fact]
    public void GetPresenter_WithoutLetterbox_ReturnsNull()
    {
        using var pipeline = CreatePipeline(new FakeEffect("a", 0));

        Assert.Null(pipeline.GetPresenter());
    }

    [Fact]
    public void GetPresenter_WithEnabledLetterbox_ReturnsIt()
    {
        var letterbox = new LetterboxEffect(1280, 720);
        using var pipeline = CreatePipeline(letterbox);

        Assert.Same(letterbox, pipeline.GetPresenter());
    }

    [Fact]
    public void GetPresenter_WithDisabledLetterbox_ReturnsNull()
    {
        var letterbox = new LetterboxEffect(1280, 720) { Enabled = false };
        using var pipeline = CreatePipeline(letterbox);

        Assert.Null(pipeline.GetPresenter());
    }

    [Fact]
    public void ExecuteToIntermediate_NoEffects_ReturnsMainWithoutApplying()
    {
        using var pipeline = CreatePipeline(new LetterboxEffect(1280, 720));

        var result = pipeline.ExecuteToIntermediate(Substitute.For<IRenderer>(), Main, PingPong, 1, 1920, 1080);

        Assert.Equal(Main, result);
    }

    [Fact]
    public void ExecuteToIntermediate_OneEffect_ReadsMainWritesPingPong()
    {
        var effect = new FakeEffect("a", 0);
        using var pipeline = CreatePipeline(effect, new LetterboxEffect(1280, 720));

        var result = pipeline.ExecuteToIntermediate(Substitute.For<IRenderer>(), Main, PingPong, 1, 1920, 1080);

        Assert.Equal(PingPong, result);
        Assert.Equal(new[] { (Main, PingPong) }, effect.Calls);
    }

    [Fact]
    public void ExecuteToIntermediate_TwoEffects_PingPongsAndEndsOnMain()
    {
        var first = new FakeEffect("a", 0);
        var second = new FakeEffect("b", 1);
        var log = new List<string>();
        first.Log = log;
        second.Log = log;
        using var pipeline = CreatePipeline(second, first, new LetterboxEffect(1280, 720));

        var result = pipeline.ExecuteToIntermediate(Substitute.For<IRenderer>(), Main, PingPong, 1, 1920, 1080);

        Assert.Equal(Main, result);
        Assert.Equal(new[] { "a", "b" }, log);
        Assert.Equal(new[] { (Main, PingPong) }, first.Calls);
        Assert.Equal(new[] { (PingPong, Main) }, second.Calls);
    }

    [Fact]
    public void ExecuteToIntermediate_SkipsDisabledEffects()
    {
        var disabled = new FakeEffect("off", 0) { Enabled = false };
        var active = new FakeEffect("on", 1);
        using var pipeline = CreatePipeline(disabled, active);

        var result = pipeline.ExecuteToIntermediate(Substitute.For<IRenderer>(), Main, PingPong, 1, 1920, 1080);

        Assert.Empty(disabled.Calls);
        Assert.Equal(PingPong, result);
    }

    [Fact]
    public void ExecuteToIntermediate_EffectThrows_StopsAndReturnsLastValidOutput()
    {
        var first = new FakeEffect("a", 0);
        var failing = new FakeEffect("b", 1) { Throw = true };
        var third = new FakeEffect("c", 2);
        using var pipeline = CreatePipeline(first, failing, third);

        var result = pipeline.ExecuteToIntermediate(Substitute.For<IRenderer>(), Main, PingPong, 1, 1920, 1080);

        Assert.Equal(PingPong, result);
        Assert.Empty(third.Calls);
    }

    [Fact]
    public void ExecuteToIntermediate_AfterDispose_Throws()
    {
        var pipeline = CreatePipeline();
        pipeline.Dispose();

        Assert.Throws<ObjectDisposedException>(() =>
            pipeline.ExecuteToIntermediate(Substitute.For<IRenderer>(), Main, PingPong, 1, 1920, 1080));
    }

    private sealed class FakeEffect(string name, int order) : ISDL3PostProcessEffect
    {
        public List<(nint Source, nint Target)> Calls { get; } = [];
        public List<string>? Log { get; set; }
        public bool Throw { get; set; }
        public int Order { get; } = order;
        public string Name { get; } = name;
        public bool Enabled { get; set; } = true;

        public void Apply(IRenderer renderer, nint sourceTexture, nint targetTexture, nint commandBuffer)
        {
            if (Throw)
                throw new InvalidOperationException("boom");

            Calls.Add((sourceTexture, targetTexture));
            Log?.Add(Name);
        }

        public void SetDimensions(int width, int height)
        {
        }
    }
}
