using System.Numerics;

namespace Brine2D.Core;

/// <summary>
/// A cubic Bézier curve defined by a start point, two control points and an end point.
/// Quadratic curves are supported through <see cref="Quadratic"/>.
/// </summary>
public readonly struct BezierCurve : IEquatable<BezierCurve>
{
    private const float TangentEpsilonSquared = 1e-12f;
    private const float TangentNudge = 1e-3f;

    /// <summary>
    /// Creates a cubic curve.
    /// </summary>
    /// <param name="start">First point of the curve.</param>
    /// <param name="control1">Control point that pulls the curve away from <paramref name="start"/>.</param>
    /// <param name="control2">Control point that pulls the curve toward <paramref name="end"/>.</param>
    /// <param name="end">Last point of the curve.</param>
    public BezierCurve(Vector2 start, Vector2 control1, Vector2 control2, Vector2 end)
    {
        Start = start;
        Control1 = control1;
        Control2 = control2;
        End = end;
    }

    /// <summary>
    /// First point of the curve.
    /// </summary>
    public Vector2 Start { get; }

    /// <summary>
    /// Control point that pulls the curve away from <see cref="Start"/>.
    /// </summary>
    public Vector2 Control1 { get; }

    /// <summary>
    /// Control point that pulls the curve toward <see cref="End"/>.
    /// </summary>
    public Vector2 Control2 { get; }

    /// <summary>
    /// Last point of the curve.
    /// </summary>
    public Vector2 End { get; }

    /// <summary>
    /// Creates a quadratic curve (one control point) as an equivalent cubic curve.
    /// </summary>
    /// <param name="start">First point of the curve.</param>
    /// <param name="control">The single control point.</param>
    /// <param name="end">Last point of the curve.</param>
    public static BezierCurve Quadratic(Vector2 start, Vector2 control, Vector2 end) =>
        new(
            start,
            start + 2f / 3f * (control - start),
            end + 2f / 3f * (control - end),
            end);

    /// <summary>
    /// Creates a straight line as a curve.
    /// </summary>
    /// <param name="start">First point.</param>
    /// <param name="end">Last point.</param>
    public static BezierCurve Line(Vector2 start, Vector2 end) =>
        new(start, Vector2.Lerp(start, end, 1f / 3f), Vector2.Lerp(start, end, 2f / 3f), end);

    /// <summary>
    /// Gets the point on the curve at parameter <paramref name="t"/>.
    /// </summary>
    /// <param name="t">Curve parameter, clamped to [0, 1]. Equal steps in <c>t</c> are not equal distances along the curve; use <see cref="CurvePath"/> for constant speed.</param>
    public Vector2 GetPoint(float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        var u = 1f - t;
        return u * u * u * Start
               + 3f * u * u * t * Control1
               + 3f * u * t * t * Control2
               + t * t * t * End;
    }

    /// <summary>
    /// Gets the direction of travel at parameter <paramref name="t"/> as a unit vector.
    /// Returns <see cref="Vector2.Zero"/> only when the whole curve is a single point.
    /// </summary>
    /// <param name="t">Curve parameter, clamped to [0, 1].</param>
    public Vector2 GetTangent(float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        var derivative = GetDerivative(t);
        if (derivative.LengthSquared() < TangentEpsilonSquared)
        {
            // Coincident control points make the derivative vanish at the ends; sample just inside instead.
            derivative = GetDerivative(t < 0.5f ? t + TangentNudge : t - TangentNudge);
        }

        return derivative.LengthSquared() < TangentEpsilonSquared
            ? Vector2.Zero
            : Vector2.Normalize(derivative);
    }

    /// <summary>
    /// Approximates the length of the curve by summing straight segments.
    /// </summary>
    /// <param name="segments">Number of segments to sample. More is more accurate.</param>
    public float GetLength(int segments = 32)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(segments, 1);

        var length = 0f;
        var previous = Start;
        for (var i = 1; i <= segments; i++)
        {
            var point = GetPoint((float)i / segments);
            length += Vector2.Distance(previous, point);
            previous = point;
        }

        return length;
    }

    /// <inheritdoc />
    public bool Equals(BezierCurve other) =>
        Start == other.Start && Control1 == other.Control1 && Control2 == other.Control2 && End == other.End;

    /// <inheritdoc />
    public override bool Equals(object? obj) => obj is BezierCurve other && Equals(other);

    /// <inheritdoc />
    public override int GetHashCode() => HashCode.Combine(Start, Control1, Control2, End);

    /// <summary>
    /// Returns true when both curves have identical points.
    /// </summary>
    public static bool operator ==(BezierCurve left, BezierCurve right) => left.Equals(right);

    /// <summary>
    /// Returns true when the curves differ.
    /// </summary>
    public static bool operator !=(BezierCurve left, BezierCurve right) => !left.Equals(right);

    private Vector2 GetDerivative(float t)
    {
        var u = 1f - t;
        return 3f * u * u * (Control1 - Start)
               + 6f * u * t * (Control2 - Control1)
               + 3f * t * t * (End - Control2);
    }
}
