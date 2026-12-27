using System.Numerics;

namespace Brine2D.Core;

/// <summary>
/// A path made of one or more <see cref="BezierCurve"/> segments that you can travel along at constant speed.
/// </summary>
/// <remarks>
/// A plain Bézier parameter moves faster and slower along different parts of a curve. A <see cref="CurvePath"/>
/// measures the curves once up front so that <see cref="GetPointAtDistance"/> advances the same number of pixels
/// per second everywhere. Typical use: keep a <c>distance</c> value, add <c>speed * deltaTime</c> each frame,
/// and place the entity at <see cref="GetPointAtDistance"/>.
/// </remarks>
public sealed class CurvePath
{
    private const int DefaultSamplesPerCurve = 32;

    private readonly BezierCurve[] _curves;
    private readonly float[][] _sampleLengths;
    private readonly float[] _curveStarts;
    private readonly int _samplesPerCurve;

    /// <summary>
    /// Creates a path from curves that are traversed in order. The curves are not required to connect.
    /// </summary>
    /// <param name="curves">At least one curve.</param>
    /// <param name="samplesPerCurve">Measurement accuracy per curve. Higher is smoother but costs more to build.</param>
    public CurvePath(IEnumerable<BezierCurve> curves, int samplesPerCurve = DefaultSamplesPerCurve)
    {
        ArgumentNullException.ThrowIfNull(curves);
        ArgumentOutOfRangeException.ThrowIfLessThan(samplesPerCurve, 1);

        _curves = curves.ToArray();
        if (_curves.Length == 0)
            throw new ArgumentException("A path needs at least one curve.", nameof(curves));

        _samplesPerCurve = samplesPerCurve;
        _sampleLengths = new float[_curves.Length][];
        _curveStarts = new float[_curves.Length];

        var total = 0f;
        for (var i = 0; i < _curves.Length; i++)
        {
            var table = new float[samplesPerCurve + 1];
            var previous = _curves[i].Start;
            for (var s = 1; s <= samplesPerCurve; s++)
            {
                var point = _curves[i].GetPoint((float)s / samplesPerCurve);
                table[s] = table[s - 1] + Vector2.Distance(previous, point);
                previous = point;
            }

            _sampleLengths[i] = table;
            _curveStarts[i] = total;
            total += table[samplesPerCurve];
        }

        Length = total;
    }

    /// <summary>
    /// Creates a path from a single curve.
    /// </summary>
    /// <param name="curve">The curve.</param>
    /// <param name="samplesPerCurve">Measurement accuracy.</param>
    public CurvePath(BezierCurve curve, int samplesPerCurve = DefaultSamplesPerCurve)
        : this([curve], samplesPerCurve)
    {
    }

    /// <summary>
    /// Total length of the path in world units.
    /// </summary>
    public float Length { get; }

    /// <summary>
    /// The curves that make up the path, in travel order.
    /// </summary>
    public IReadOnlyList<BezierCurve> Curves => _curves;

    /// <summary>
    /// Gets the position after travelling <paramref name="distance"/> along the path.
    /// </summary>
    /// <param name="distance">Distance from the start, clamped to [0, <see cref="Length"/>].</param>
    public Vector2 GetPointAtDistance(float distance)
    {
        Locate(distance, out var index, out var t);
        return _curves[index].GetPoint(t);
    }

    /// <summary>
    /// Gets the unit direction of travel after <paramref name="distance"/> along the path.
    /// Use it to rotate a sprite to face where it is going.
    /// </summary>
    /// <param name="distance">Distance from the start, clamped to [0, <see cref="Length"/>].</param>
    public Vector2 GetTangentAtDistance(float distance)
    {
        Locate(distance, out var index, out var t);
        return _curves[index].GetTangent(t);
    }

    /// <summary>
    /// Gets the position at a fraction of the total length.
    /// </summary>
    /// <param name="progress">0 is the start and 1 is the end, clamped.</param>
    public Vector2 GetPoint(float progress) => GetPointAtDistance(Math.Clamp(progress, 0f, 1f) * Length);

    /// <summary>
    /// Gets the unit direction of travel at a fraction of the total length.
    /// </summary>
    /// <param name="progress">0 is the start and 1 is the end, clamped.</param>
    public Vector2 GetTangent(float progress) => GetTangentAtDistance(Math.Clamp(progress, 0f, 1f) * Length);

    private void Locate(float distance, out int curveIndex, out float t)
    {
        distance = Math.Clamp(distance, 0f, Length);

        curveIndex = _curves.Length - 1;
        for (var i = 0; i < _curves.Length - 1; i++)
        {
            if (distance < _curveStarts[i + 1])
            {
                curveIndex = i;
                break;
            }
        }

        var table = _sampleLengths[curveIndex];
        var local = Math.Min(distance - _curveStarts[curveIndex], table[_samplesPerCurve]);

        var low = 0;
        var high = _samplesPerCurve;
        while (high - low > 1)
        {
            var mid = (low + high) / 2;
            if (table[mid] <= local)
                low = mid;
            else
                high = mid;
        }

        var span = table[low + 1] - table[low];
        var fraction = span > 0f ? (local - table[low]) / span : 0f;
        t = (low + fraction) / _samplesPerCurve;
    }
}
