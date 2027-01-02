using System.Numerics;
using Brine2D.Physics;

namespace Brine2D.Tests.Physics;

public class PolygonSplitterTests
{
    private static float Area(IReadOnlyList<Vector2> p)
    {
        var sum = 0f;
        for (var i = 0; i < p.Count; i++)
            sum += p[i].X * p[(i + 1) % p.Count].Y - p[(i + 1) % p.Count].X * p[i].Y;
        return MathF.Abs(sum / 2f);
    }

    private static List<Vector2[]> SplitCovering(params Vector2[] outline)
    {
        var pieces = PolygonSplitter.Split(outline)!;

        Assert.All(pieces, piece =>
        {
            Assert.InRange(piece.Length, 3, ShapeDefinition.MaxPolygonVertices);
            _ = new PolygonShape(piece); // Throws in debug builds if not convex.
        });
        Assert.Equal(Area(outline), pieces.Sum(Area), 1);

        return pieces;
    }

    // Outlines drawn in Tiled.
    [Fact]
    public void SlightlyDentedOutline_IsSplit()
        => Assert.Equal(2, SplitCovering(
            new(0, 0), new(58.9f, 15.5f), new(30f, 57.6f), new(-26.5f, 46.8f), new(-42.9f, -0.6f), new(-6.7f, -8.8f)).Count);

    [Fact]
    public void DeeplyDentedOutline_IsSplit_InEitherDirection()
    {
        Vector2[] outline =
            [new(0, 0), new(75.7f, 4.1f), new(19f, 36.9f), new(68.8f, 66.2f), new(-37.3f, 68.2f), new(-28.3f, -16.4f), new(-5.4f, 38.4f)];

        Assert.InRange(SplitCovering(outline).Count, 2, 5);
        Assert.InRange(SplitCovering([.. outline.Reverse()]).Count, 2, 5);
    }

    [Fact]
    public void ManyCorners_AreSplit()
    {
        var circle = Enumerable.Range(0, 20)
            .Select(i => new Vector2(MathF.Cos(i * MathF.Tau / 20), MathF.Sin(i * MathF.Tau / 20)) * 50)
            .ToArray();

        Assert.Equal(3, SplitCovering(circle).Count);
    }

    [Fact]
    public void PointsAlongAnEdge_AreDropped()
    {
        var piece = Assert.Single(PolygonSplitter.Split(
            [new(0, 0), new(5, 0), new(10, 0), new(10, 10), new(10, 10), new(0, 10)])!);

        Assert.Equal(4, piece.Length);
    }

    [Fact]
    public void OutlinesThatCrossOrHaveNoArea_AreRefused()
    {
        Assert.Null(PolygonSplitter.Split([new(0, 0), new(10, 10), new(10, 0), new(0, 10)]));
        Assert.Null(PolygonSplitter.Split([new(0, 0), new(5, 0), new(10, 0)]));
    }
}
