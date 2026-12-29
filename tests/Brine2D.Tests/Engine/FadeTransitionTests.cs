using Brine2D.Core;
using Brine2D.Engine.Transitions;
using Brine2D.Rendering;
using NSubstitute;

namespace Brine2D.Tests.Engine;

public class FadeTransitionTests
{
    private static float Beyond(float edge) => Arg.Is<float>(v => v < edge);

    private static float Exceeds(float size) => Arg.Is<float>(v => v > size);

    [Fact]
    public void Render_CoversRendererSize_NotCameraViewport()
    {
        var renderer = Substitute.For<IRenderer>();
        renderer.Width.Returns(1920);
        renderer.Height.Returns(1080);
        renderer.Camera.Returns((ICamera?)null);
        var transition = new FadeTransition(1f, Color.Black);
        transition.Begin();
        transition.Update(new GameTime(TimeSpan.Zero, TimeSpan.FromSeconds(0.5)));

        transition.Render(renderer);

        renderer.Received(1).DrawRectangleFilled(Beyond(0f), Beyond(0f), Exceeds(1920f), Exceeds(1080f), Arg.Is<Color>(c => c.A == 255), Arg.Any<float>());
    }

    [Fact]
    public void Render_ExtendsPastEveryEdge_SoLetterboxBarsAreCovered()
    {
        var renderer = Substitute.For<IRenderer>();
        renderer.Width.Returns(1280);
        renderer.Height.Returns(720);
        var rects = new List<(float X, float Y, float W, float H)>();
        renderer.When(r => r.DrawRectangleFilled(Arg.Any<float>(), Arg.Any<float>(), Arg.Any<float>(), Arg.Any<float>(), Arg.Any<Color>(), Arg.Any<float>()))
            .Do(call => rects.Add((call.ArgAt<float>(0), call.ArgAt<float>(1), call.ArgAt<float>(2), call.ArgAt<float>(3))));
        var transition = new FadeTransition(1f, Color.White);
        transition.Begin();
        transition.Update(new GameTime(TimeSpan.Zero, TimeSpan.FromSeconds(0.5)));

        transition.Render(renderer);

        var rect = Assert.Single(rects);
        Assert.True(rect.X <= -1280f);
        Assert.True(rect.Y <= -720f);
        Assert.True(rect.X + rect.W >= 2 * 1280f);
        Assert.True(rect.Y + rect.H >= 2 * 720f);
    }

    [Fact]
    public void Render_FirstHalf_FadesAlphaIn()
    {
        var renderer = Substitute.For<IRenderer>();
        renderer.Width.Returns(100);
        renderer.Height.Returns(100);
        var transition = new FadeTransition(1f, Color.Black);
        transition.Begin();
        transition.Update(new GameTime(TimeSpan.Zero, TimeSpan.FromSeconds(0.25)));

        transition.Render(renderer);

        renderer.Received(1).DrawRectangleFilled(
            Beyond(0f), Beyond(0f), Exceeds(100f), Exceeds(100f), Arg.Is<Color>(c => c.A > 100 && c.A < 150), Arg.Any<float>());
    }

    [Fact]
    public void Render_AtStart_IsFullyTransparent()
    {
        var renderer = Substitute.For<IRenderer>();
        renderer.Width.Returns(100);
        renderer.Height.Returns(100);
        var transition = new FadeTransition(1f, Color.Black);
        transition.Begin();

        transition.Render(renderer);

        renderer.Received(1).DrawRectangleFilled(
            Arg.Any<float>(), Arg.Any<float>(), Arg.Any<float>(), Arg.Any<float>(), Arg.Is<Color>(c => c.A == 0), Arg.Any<float>());
    }

    [Theory]
    [InlineData(0.0, true)]
    [InlineData(0.49, true)]
    [InlineData(0.5, false)]
    [InlineData(0.9, false)]
    [InlineData(1.0, false)]
    public void ShowsOutgoingScene_OnlyDuringFirstHalf(double elapsedSeconds, bool expected)
    {
        var transition = new FadeTransition(1f);
        transition.Begin();
        if (elapsedSeconds > 0)
            transition.Update(new GameTime(TimeSpan.Zero, TimeSpan.FromSeconds(elapsedSeconds)));

        Assert.Equal(expected, transition.ShowsOutgoingScene);
    }

    [Fact]
    public void Render_WhenComplete_DrawsNothing()
    {
        var renderer = Substitute.For<IRenderer>();
        var transition = new FadeTransition(0.5f);
        transition.Begin();
        transition.Update(new GameTime(TimeSpan.Zero, TimeSpan.FromSeconds(1)));

        transition.Render(renderer);

        renderer.DidNotReceiveWithAnyArgs().DrawRectangleFilled(default, default, default, default, default, default);
    }

    [Fact]
    public void Render_SecondHalf_FadesAlphaOut()
    {
        var renderer = Substitute.For<IRenderer>();
        renderer.Width.Returns(100);
        renderer.Height.Returns(100);
        var transition = new FadeTransition(1f, Color.Black);
        transition.Begin();
        transition.Update(new GameTime(TimeSpan.Zero, TimeSpan.FromSeconds(0.75)));

        transition.Render(renderer);

        renderer.Received(1).DrawRectangleFilled(
            Beyond(0f), Beyond(0f), Exceeds(100f), Exceeds(100f), Arg.Is<Color>(c => c.A > 0 && c.A < 255), Arg.Any<float>());
    }
}
