using Brine2D.Core;
using Brine2D.Engine.Transitions;
using Brine2D.Rendering;
using NSubstitute;

namespace Brine2D.Tests.Engine;

public class FadeTransitionTests
{
    [Fact]
    public void Render_CoversRendererSize_NotCameraViewport()
    {
        var renderer = Substitute.For<IRenderer>();
        renderer.Width.Returns(1920);
        renderer.Height.Returns(1080);
        renderer.Camera.Returns((ICamera?)null);
        var transition = new FadeTransition(1f, Color.Black);
        transition.Begin();

        transition.Render(renderer);

        renderer.Received(1).DrawRectangleFilled(Arg.Is(0f), Arg.Is(0f), Arg.Is(1920f), Arg.Is(1080f), Arg.Is<Color>(c => c.A == 255), Arg.Any<float>());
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
            Arg.Is(0f), Arg.Is(0f), Arg.Is(100f), Arg.Is(100f), Arg.Is<Color>(c => c.A > 0 && c.A < 255), Arg.Any<float>());
    }
}
