using FluentAssertions;
using System.Numerics;
using Brine2D.Core;

namespace Brine2D.Tests.Core;

public class CurvePathTests
{
    [Fact]
    public void Constructor_NoCurves_Throws()
    {
        Assert.Throws<ArgumentException>(() => new CurvePath(Array.Empty<BezierCurve>()));
    }

    [Fact]
    public void Constructor_NullCurves_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => new CurvePath((IEnumerable<BezierCurve>)null!));
    }

    [Fact]
    public void Constructor_NonPositiveSamples_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new CurvePath(BezierCurve.Line(Vector2.Zero, Vector2.One), 0));
    }

    [Fact]
    public void Length_SumsAllCurves()
    {
        var path = new CurvePath(
        [
            BezierCurve.Line(new Vector2(0, 0), new Vector2(100, 0)),
            BezierCurve.Line(new Vector2(100, 0), new Vector2(100, 50))
        ]);

        path.Length.Should().BeApproximately(150f, 1e-2f);
        path.Curves.Should().HaveCount(2);
    }

    [Fact]
    public void GetPointAtDistance_OnStraightLine_IsLinearInDistance()
    {
        var path = new CurvePath(BezierCurve.Line(new Vector2(0, 0), new Vector2(100, 0)));

        path.GetPointAtDistance(25f).X.Should().BeApproximately(25f, 1e-2f);
        path.GetPointAtDistance(80f).X.Should().BeApproximately(80f, 1e-2f);
    }

    [Fact]
    public void GetPointAtDistance_MovesAtConstantSpeedOnUnevenCurve()
    {
        // Control points bunched at one end make the raw parameter run unevenly.
        var curve = new BezierCurve(
            new Vector2(0, 0), new Vector2(10, 0), new Vector2(20, 0), new Vector2(300, 0));
        var path = new CurvePath(curve, 128);

        var previous = path.GetPointAtDistance(0f);
        var step = path.Length / 20f;
        for (var i = 1; i <= 20; i++)
        {
            var current = path.GetPointAtDistance(i * step);
            Vector2.Distance(previous, current).Should().BeApproximately(step, step * 0.02f);
            previous = current;
        }
    }

    [Fact]
    public void GetPointAtDistance_BeyondEnds_IsClamped()
    {
        var path = new CurvePath(BezierCurve.Line(new Vector2(0, 0), new Vector2(100, 0)));

        path.GetPointAtDistance(-50f).Should().Be(new Vector2(0, 0));
        var end = path.GetPointAtDistance(500f);
        end.X.Should().BeApproximately(100f, 1e-3f);
    }

    [Fact]
    public void GetPointAtDistance_CrossesIntoSecondCurve()
    {
        var path = new CurvePath(
        [
            BezierCurve.Line(new Vector2(0, 0), new Vector2(100, 0)),
            BezierCurve.Line(new Vector2(100, 0), new Vector2(100, 100))
        ]);

        var point = path.GetPointAtDistance(150f);

        point.X.Should().BeApproximately(100f, 1e-2f);
        point.Y.Should().BeApproximately(50f, 1e-2f);
    }

    [Fact]
    public void GetPoint_UsesFractionOfTotalLength()
    {
        var path = new CurvePath(BezierCurve.Line(new Vector2(0, 0), new Vector2(200, 0)));

        path.GetPoint(0.5f).X.Should().BeApproximately(100f, 1e-2f);
        path.GetPoint(2f).X.Should().BeApproximately(200f, 1e-2f);
        path.GetPoint(-1f).X.Should().BeApproximately(0f, 1e-2f);
    }

    [Fact]
    public void GetTangentAtDistance_FollowsSegmentDirection()
    {
        var path = new CurvePath(
        [
            BezierCurve.Line(new Vector2(0, 0), new Vector2(100, 0)),
            BezierCurve.Line(new Vector2(100, 0), new Vector2(100, 100))
        ]);

        var first = path.GetTangentAtDistance(50f);
        var second = path.GetTangentAtDistance(150f);

        first.X.Should().BeApproximately(1f, 1e-3f);
        second.Y.Should().BeApproximately(1f, 1e-3f);
        path.GetTangent(0.25f).X.Should().BeApproximately(1f, 1e-3f);
    }

    [Fact]
    public void ZeroLengthPath_ReturnsStartPoint()
    {
        var point = new Vector2(7, 9);
        var path = new CurvePath(new BezierCurve(point, point, point, point));

        path.Length.Should().Be(0f);
        path.GetPointAtDistance(10f).Should().Be(point);
    }
}
