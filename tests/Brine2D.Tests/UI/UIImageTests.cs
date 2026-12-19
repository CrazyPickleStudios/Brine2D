using System.Numerics;
using Brine2D.Core;
using Brine2D.Rendering;
using Brine2D.UI;
using NSubstitute;

namespace Brine2D.Tests.UI;

public class UIImageTests
{
    [Fact]
    public void Render_SourceRectFromLargerAtlas_ScalesUsingSourceRectNotWholeTexture()
    {
        var atlas = Substitute.For<ITexture>();
        atlas.Width.Returns(1024);
        atlas.Height.Returns(512);
        var renderer = Substitute.For<IRenderer>();
        var image = new UIImage(atlas, Vector2.Zero, new Vector2(24f, 24f))
        {
            SourceRect = new Rectangle(64, 0, 32, 32)
        };

        image.Render(renderer);

        renderer.Received(1).DrawTexture(
            atlas,
            new Vector2(12f, 12f),
            new Rectangle(64, 0, 32, 32),
            new Vector2(0.5f, 0.5f),
            0f,
            new Vector2(0.75f, 0.75f),
            Arg.Any<Color?>(),
            SpriteFlip.None);
    }

    [Fact]
    public void Render_SourceRectWiderThanTarget_LetterboxesToSourceRectAspect()
    {
        var atlas = Substitute.For<ITexture>();
        atlas.Width.Returns(512);
        atlas.Height.Returns(512);
        var renderer = Substitute.For<IRenderer>();
        var image = new UIImage(atlas, Vector2.Zero, new Vector2(40f, 40f))
        {
            SourceRect = new Rectangle(0, 0, 40, 20)
        };

        image.Render(renderer);

        renderer.Received(1).DrawTexture(
            atlas,
            new Vector2(20f, 20f),
            new Rectangle(0, 0, 40, 20),
            new Vector2(0.5f, 0.5f),
            0f,
            new Vector2(1f, 1f),
            Arg.Any<Color?>(),
            SpriteFlip.None);
    }
}
