using FluentAssertions;
using System.Numerics;
using Brine2D.Core;

namespace Brine2D.Tests.Core;

public class BezierCurveTests
{
    private static readonly BezierCurve Arc = new(
        new Vector2(0, 0), new Vector2(0, 100), new Vector2(100, 100), new Vector2(100, 0));

    [Fact]
    public void GetPoint_AtEnds_ReturnsEndpoints()
    {
        Arc.GetPoint(0f).Should().Be(new Vector2(0, 0));
        Arc.GetPoint(1f).Should().Be(new Vector2(100, 0));
    }

    [Fact]
    public void GetPoint_AtMiddle_MatchesCubicFormula()
    {
        var point = Arc.GetPoint(0.5f);

        point.X.Should().BeApproximately(50f, 1e-3f);
        point.Y.Should().BeApproximately(75f, 1e-3f);
    }

    [Fact]
    public void GetPoint_OutsideRange_IsClamped()
    {
        Arc.GetPoint(-1f).Should().Be(Arc.GetPoint(0f));
        Arc.GetPoint(2f).Should().Be(Arc.GetPoint(1f));
    }

    [Fact]
    public void Line_GetPoint_IsLinear()
    {
        var line = BezierCurve.Line(new Vector2(0, 0), new Vector2(30, 40));

        var point = line.GetPoint(0.5f);

        point.X.Should().BeApproximately(15f, 1e-3f);
        point.Y.Should().BeApproximately(20f, 1e-3f);
        line.GetLength().Should().BeApproximately(50f, 1e-2f);
    }

    [Fact]
    public void Quadratic_MatchesQuadraticFormula()
    {
        var start = new Vector2(0, 0);
        var control = new Vector2(50, 100);
        var end = new Vector2(100, 0);
        var curve = BezierCurve.Quadratic(start, control, end);

        foreach (var t in new[] { 0f, 0.25f, 0.5f, 0.8f, 1f })
        {
            var u = 1f - t;
            var expected = u * u * start + 2f * u * t * control + t * t * end;

            var actual = curve.GetPoint(t);

            actual.X.Should().BeApproximately(expected.X, 1e-3f);
            actual.Y.Should().BeApproximately(expected.Y, 1e-3f);
        }
    }

    [Fact]
    public void GetTangent_IsUnitLengthAndPointsAlongTravel()
    {
        var tangent = Arc.GetTangent(0f);

        tangent.Length().Should().BeApproximately(1f, 1e-4f);
        tangent.Y.Should().BeGreaterThan(0.99f);
        Arc.GetTangent(1f).Y.Should().BeLessThan(-0.99f);
    }

    [Fact]
    public void GetTangent_CoincidentControlPointAtStart_StillHasDirection()
    {
        var curve = new BezierCurve(new Vector2(0, 0), new Vector2(0, 0), new Vector2(50, 0), new Vector2(100, 0));

        var tangent = curve.GetTangent(0f);

        tangent.X.Should().BeApproximately(1f, 1e-3f);
    }

    [Fact]
    public void GetTangent_SinglePoint_IsZero()
    {
        var point = new Vector2(5, 5);
        var curve = new BezierCurve(point, point, point, point);

        curve.GetTangent(0.5f).Should().Be(Vector2.Zero);
    }

    [Fact]
    public void GetLength_ApproximatesKnownCurve()
    {
        BezierCurve.Line(new Vector2(0, 0), new Vector2(100, 0)).GetLength(8).Should().BeApproximately(100f, 1e-2f);
        Arc.GetLength(64).Should().BeGreaterThan(100f);
    }

    [Fact]
    public void GetLength_NonPositiveSegments_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Arc.GetLength(0));
    }

    [Fact]
    public void Equality_ComparesAllPoints()
    {
        var same = new BezierCurve(Arc.Start, Arc.Control1, Arc.Control2, Arc.End);
        var different = new BezierCurve(Arc.Start, Arc.Control1, Arc.Control2, new Vector2(1, 1));

        (Arc == same).Should().BeTrue();
        Arc.GetHashCode().Should().Be(same.GetHashCode());
        (Arc != different).Should().BeTrue();
        Arc.Equals((object)different).Should().BeFalse();
    }
}
