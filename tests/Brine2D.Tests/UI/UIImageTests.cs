using System.Numerics;
using Brine2D.Core;
using Brine2D.Rendering;
using Brine2D.Rendering.TextureAtlas;
using Brine2D.UI;
using NSubstitute;

namespace Brine2D.Tests.UI;

public class UIImageTests
{
    private static AtlasRegion CreateRegion(Rectangle sourceRect)
    {
        var atlas = Substitute.For<ITexture>();
        atlas.Width.Returns(1024);
        atlas.Height.Returns(512);
        return new AtlasRegion("hero", sourceRect, atlas);
    }

    [Fact]
    public void FromRegion_SetsAtlasTextureAndSourceRect()
    {
        var region = CreateRegion(new Rectangle(64, 32, 48, 16));

        var image = UIImage.FromRegion(region, new Vector2(5f, 6f));

        Assert.Same(region.AtlasTexture, image.Texture);
        Assert.Equal(new Rectangle(64, 32, 48, 16), image.SourceRect);
        Assert.Equal(new Vector2(5f, 6f), image.Position);
    }

    [Fact]
    public void FromRegion_WithoutSize_SizesToRegion()
    {
        var region = CreateRegion(new Rectangle(64, 32, 48, 16));

        var image = UIImage.FromRegion(region, Vector2.Zero);

        Assert.Equal(new Vector2(48f, 16f), image.Size);
    }

    [Fact]
    public void FromRegion_WithSize_KeepsExplicitSize()
    {
        var region = CreateRegion(new Rectangle(64, 32, 48, 16));

        var image = UIImage.FromRegion(region, Vector2.Zero, new Vector2(100f, 50f));

        Assert.Equal(new Vector2(100f, 50f), image.Size);
    }

    [Fact]
    public void SetRegion_AutoSizeFalse_LeavesSizeUnchanged()
    {
        var image = new UIImage(null, Vector2.Zero, new Vector2(10f, 10f));

        image.SetRegion(CreateRegion(new Rectangle(0, 0, 48, 16)));

        Assert.Equal(new Vector2(10f, 10f), image.Size);
    }

    [Fact]
    public void SetRegion_Null_Throws()
    {
        var image = new UIImage(null, Vector2.Zero, new Vector2(10f, 10f));

        Assert.Throws<ArgumentNullException>(() => image.SetRegion(null!));
    }

    [Fact]
    public void Render_FromRegion_DrawsOnlyTheRegion()
    {
        var region = CreateRegion(new Rectangle(64, 0, 32, 32));
        var renderer = Substitute.For<IRenderer>();
        var image = UIImage.FromRegion(region, Vector2.Zero, new Vector2(24f, 24f));

        image.Render(renderer);

        renderer.Received(1).DrawTexture(
            region.AtlasTexture,
            new Vector2(12f, 12f),
            new Rectangle(64, 0, 32, 32),
            new Vector2(0.5f, 0.5f),
            0f,
            new Vector2(0.75f, 0.75f),
            Arg.Any<Color?>(),
            SpriteFlip.None);
    }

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
