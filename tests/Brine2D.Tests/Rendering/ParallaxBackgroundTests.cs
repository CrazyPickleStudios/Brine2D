using System.Numerics;
using Brine2D.Core;
using Brine2D.Rendering;
using FluentAssertions;
using NSubstitute;

namespace Brine2D.Tests.Rendering;

public class ParallaxBackgroundTests
{
    private static ITexture CreateTexture(int width = 100, int height = 50)
    {
        var texture = Substitute.For<ITexture>();
        texture.Width.Returns(width);
        texture.Height.Returns(height);
        return texture;
    }

    [Fact]
    public void Constructor_NullTexture_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => new ParallaxLayer(null!));
    }

    [Fact]
    public void GetPlacement_ParallaxOne_StaysAtWorldOffsetWhenViewMoves()
    {
        var layer = new ParallaxLayer(CreateTexture()) { Offset = new Vector2(10, 20) };

        var atOrigin = layer.GetPlacement(new Rectangle(0, 0, 200, 100));
        var scrolled = layer.GetPlacement(new Rectangle(500, 300, 200, 100));

        atOrigin.Origin.Should().Be(new Vector2(10, 20));
        scrolled.Origin.Should().Be(new Vector2(10, 20));
    }

    [Fact]
    public void GetPlacement_ParallaxZero_FollowsTheView()
    {
        var layer = new ParallaxLayer(CreateTexture(), 0f, 0f) { Offset = new Vector2(10, 20) };

        var placement = layer.GetPlacement(new Rectangle(500, 300, 200, 100));

        placement.Origin.Should().Be(new Vector2(510, 320));
    }

    [Fact]
    public void GetPlacement_HalfParallax_MovesHalfAsFastAsView()
    {
        var layer = new ParallaxLayer(CreateTexture(), 0.5f, 1f);

        var placement = layer.GetPlacement(new Rectangle(400, 0, 200, 100));

        placement.Origin.X.Should().BeApproximately(200f, 1e-3f);
    }

    [Fact]
    public void GetPlacement_RepeatX_CoversViewWithWholeTiles()
    {
        var layer = new ParallaxLayer(CreateTexture(100, 50));

        var placement = layer.GetPlacement(new Rectangle(150, 0, 320, 50));

        placement.FirstColumn.Should().Be(1);
        placement.ColumnCount.Should().Be(4);
        var left = placement.Origin.X + placement.FirstColumn * placement.TileSize.X;
        var right = placement.Origin.X + (placement.FirstColumn + placement.ColumnCount) * placement.TileSize.X;
        left.Should().BeLessThanOrEqualTo(150f);
        right.Should().BeGreaterThanOrEqualTo(470f);
    }

    [Fact]
    public void GetPlacement_RepeatXWithNegativeView_UsesNegativeTileIndices()
    {
        var layer = new ParallaxLayer(CreateTexture(100, 50));

        var placement = layer.GetPlacement(new Rectangle(-250, 0, 100, 50));

        placement.FirstColumn.Should().Be(-3);
        placement.ColumnCount.Should().Be(2);
    }

    [Fact]
    public void GetPlacement_NoRepeatY_IsSingleRow()
    {
        var layer = new ParallaxLayer(CreateTexture(100, 50));

        var placement = layer.GetPlacement(new Rectangle(0, 0, 400, 600));

        placement.FirstRow.Should().Be(0);
        placement.RowCount.Should().Be(1);
    }

    [Fact]
    public void GetPlacement_RepeatY_FillsViewVertically()
    {
        var layer = new ParallaxLayer(CreateTexture(100, 50)) { RepeatY = true };

        var placement = layer.GetPlacement(new Rectangle(0, 0, 100, 120));

        placement.RowCount.Should().Be(3);
    }

    [Fact]
    public void GetPlacement_Scale_ScalesTileSize()
    {
        var layer = new ParallaxLayer(CreateTexture(100, 50)) { Scale = 2f };

        var placement = layer.GetPlacement(new Rectangle(0, 0, 400, 100));

        placement.TileSize.Should().Be(new Vector2(200, 100));
        placement.ColumnCount.Should().Be(2);
    }

    [Fact]
    public void GetPlacement_ZeroSizedTexture_DrawsNothing()
    {
        var layer = new ParallaxLayer(CreateTexture(0, 0));

        var placement = layer.GetPlacement(new Rectangle(0, 0, 400, 100));

        placement.ColumnCount.Should().Be(0);
        placement.RowCount.Should().Be(0);
    }

    [Fact]
    public void Update_AutoScroll_AccumulatesOffset()
    {
        var layer = new ParallaxLayer(CreateTexture()) { AutoScroll = new Vector2(10, -5) };

        layer.Update(2f);

        layer.ScrollOffset.Should().Be(new Vector2(20, -10));
        layer.GetPlacement(new Rectangle(0, 0, 100, 50)).Origin.Should().Be(new Vector2(20, -10));
    }

    [Fact]
    public void Draw_DrawsEachTileOfEachLayerInOrder()
    {
        var far = CreateTexture(100, 50);
        var near = CreateTexture(100, 50);
        var background = new ParallaxBackground();
        background.AddLayer(far, 0.2f);
        background.AddLayer(near, 1f);
        var context = Substitute.For<IDrawContext>();

        background.Draw(context, new Rectangle(0, 0, 200, 50));

        Received.InOrder(() =>
        {
            context.DrawTexture(far, Arg.Any<Vector2>(), Arg.Any<Rectangle?>(), Arg.Any<Vector2?>(), Arg.Any<float>(), Arg.Any<Vector2?>(), Arg.Any<Color?>(), Arg.Any<SpriteFlip>());
            context.DrawTexture(far, Arg.Any<Vector2>(), Arg.Any<Rectangle?>(), Arg.Any<Vector2?>(), Arg.Any<float>(), Arg.Any<Vector2?>(), Arg.Any<Color?>(), Arg.Any<SpriteFlip>());
            context.DrawTexture(near, Arg.Any<Vector2>(), Arg.Any<Rectangle?>(), Arg.Any<Vector2?>(), Arg.Any<float>(), Arg.Any<Vector2?>(), Arg.Any<Color?>(), Arg.Any<SpriteFlip>());
            context.DrawTexture(near, Arg.Any<Vector2>(), Arg.Any<Rectangle?>(), Arg.Any<Vector2?>(), Arg.Any<float>(), Arg.Any<Vector2?>(), Arg.Any<Color?>(), Arg.Any<SpriteFlip>());
        });
    }

    [Fact]
    public void Draw_UsesTopLeftOriginAndTilePosition()
    {
        var texture = CreateTexture(100, 50);
        var background = new ParallaxBackground();
        background.AddLayer(texture);
        var context = Substitute.For<IDrawContext>();

        background.Draw(context, new Rectangle(150, 0, 100, 50));

        context.Received(1).DrawTexture(
            texture,
            new Vector2(200, 0),
            null,
            Vector2.Zero,
            0f,
            Arg.Any<Vector2?>(),
            Arg.Any<Color?>(),
            Arg.Any<SpriteFlip>());
    }

    [Fact]
    public void Draw_AppliesOpacityToTintAlpha()
    {
        var texture = CreateTexture();
        var background = new ParallaxBackground();
        background.AddLayer(texture).Opacity = 0.5f;
        var context = Substitute.For<IDrawContext>();

        background.Draw(context, new Rectangle(0, 0, 100, 50));

        context.Received().DrawTexture(
            texture,
            Arg.Any<Vector2>(),
            Arg.Any<Rectangle?>(),
            Arg.Any<Vector2?>(),
            Arg.Any<float>(),
            Arg.Any<Vector2?>(),
            Arg.Is<Color?>(c => c.HasValue && c.Value.A == 127),
            Arg.Any<SpriteFlip>());
    }

    [Fact]
    public void Draw_SkipsHiddenAndTransparentLayers()
    {
        var hidden = CreateTexture();
        var transparent = CreateTexture();
        var background = new ParallaxBackground();
        background.AddLayer(hidden).Visible = false;
        background.AddLayer(transparent).Opacity = 0f;
        var context = Substitute.For<IDrawContext>();

        background.Draw(context, new Rectangle(0, 0, 100, 50));

        context.DidNotReceiveWithAnyArgs().DrawTexture(default!, default, default, default, default, default, default, default);
    }

    [Fact]
    public void Draw_WithCamera_UsesVisibleBounds()
    {
        var texture = CreateTexture(100, 50);
        var background = new ParallaxBackground();
        background.AddLayer(texture, 0f, 0f);
        var camera = Substitute.For<ICamera>();
        camera.GetVisibleBounds().Returns(new Rectangle(1000, 0, 100, 50));
        var context = Substitute.For<IDrawContext>();

        background.Draw(context, camera);

        context.Received(1).DrawTexture(
            texture,
            new Vector2(1000, 0),
            null,
            Vector2.Zero,
            0f,
            Arg.Any<Vector2?>(),
            Arg.Any<Color?>(),
            Arg.Any<SpriteFlip>());
    }

    [Fact]
    public void Update_AdvancesEveryLayer()
    {
        var background = new ParallaxBackground();
        var clouds = background.AddLayer(CreateTexture());
        clouds.AutoScroll = new Vector2(4, 0);

        background.Update(0.5f);
        background.Update(new GameTime(TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(0.5)));

        clouds.ScrollOffset.X.Should().BeApproximately(4f, 1e-4f);
    }

    [Fact]
    public void AddRemoveClear_ManageLayers()
    {
        var background = new ParallaxBackground();
        var layer = new ParallaxLayer(CreateTexture());

        background.Add(layer).Should().BeSameAs(background);
        background.Layers.Should().ContainSingle();

        background.Remove(layer).Should().BeTrue();
        background.Layers.Should().BeEmpty();

        background.AddLayer(CreateTexture());
        background.Clear();
        background.Layers.Should().BeEmpty();
    }
}
