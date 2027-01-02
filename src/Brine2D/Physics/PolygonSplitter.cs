using System.Numerics;

namespace Brine2D.Physics;

/// <summary>
/// Splits an outline into the convex pieces physics shapes need.
/// </summary>
internal static class PolygonSplitter
{
    // Pieces smaller than this add nothing and can be rejected by Box2D.
    private const float MinimumArea = 0.5f;

    /// <summary>
    /// Returns convex pieces of at most <see cref="ShapeDefinition.MaxPolygonVertices"/> corners that
    /// together cover the outline, or null if it crosses itself or has no area.
    /// </summary>
    public static List<Vector2[]>? Split(IReadOnlyList<Vector2> outline)
    {
        var points = Clean(outline);
        if (points.Count < 3 || CrossesItself(points)) return null;

        var area = Area(points);
        if (MathF.Abs(area) < MinimumArea) return null;
        if (area < 0) points.Reverse();

        if (points.Count <= ShapeDefinition.MaxPolygonVertices && IsConvex(points))
            return [points.ToArray()];

        var pieces = Triangulate(points);
        if (pieces is null) return null;

        Merge(points, pieces);

        return pieces
            .Select(piece => Clean(piece.ConvertAll(i => points[i])).ToArray())
            .Where(piece => piece.Length >= 3 && MathF.Abs(Area(piece)) >= MinimumArea)
            .ToList();
    }

    // Drops repeated points and ones in the middle of a straight edge.
    private static List<Vector2> Clean(IReadOnlyList<Vector2> points)
    {
        var result = points.ToList();

        for (var i = 0; i < result.Count && result.Count >= 3;)
        {
            var previous = result[(i + result.Count - 1) % result.Count];
            var next = result[(i + 1) % result.Count];

            if (MathF.Abs(Cross(previous, result[i], next)) < 1e-3f)
            {
                result.RemoveAt(i);
                i = Math.Max(0, i - 1);
            }
            else
            {
                i++;
            }
        }

        return result;
    }

    // Positive when the path a, b, c turns the same way as a positive area.
    private static float Cross(Vector2 a, Vector2 b, Vector2 c)
        => (b.X - a.X) * (c.Y - b.Y) - (b.Y - a.Y) * (c.X - b.X);

    private static float Area(IReadOnlyList<Vector2> points)
    {
        var sum = 0f;
        for (var i = 0; i < points.Count; i++)
        {
            var a = points[i];
            var b = points[(i + 1) % points.Count];
            sum += a.X * b.Y - b.X * a.Y;
        }

        return sum / 2f;
    }

    private static bool IsConvex(IReadOnlyList<Vector2> points)
    {
        for (var i = 0; i < points.Count; i++)
        {
            if (Cross(points[i], points[(i + 1) % points.Count], points[(i + 2) % points.Count]) < -1e-3f)
                return false;
        }

        return true;
    }

    private static bool CrossesItself(List<Vector2> points)
    {
        var count = points.Count;

        for (var i = 0; i < count; i++)
        {
            for (var j = i + 2; j < count; j++)
            {
                if (i == 0 && j == count - 1) continue; // Neighbours share a corner.

                if (Intersect(points[i], points[i + 1], points[j], points[(j + 1) % count]))
                    return true;
            }
        }

        return false;
    }

    private static bool Intersect(Vector2 a, Vector2 b, Vector2 c, Vector2 d)
    {
        var d1 = Cross(a, b, c);
        var d2 = Cross(a, b, d);
        var d3 = Cross(c, d, a);
        var d4 = Cross(c, d, b);

        return d1 * d2 < 0 && d3 * d4 < 0;
    }

    // Ear clipping: cut off one corner triangle at a time.
    private static List<List<int>>? Triangulate(List<Vector2> points)
    {
        var remaining = Enumerable.Range(0, points.Count).ToList();
        var triangles = new List<List<int>>();

        while (remaining.Count > 3)
        {
            var ear = -1;

            for (var i = 0; i < remaining.Count && ear < 0; i++)
            {
                var a = remaining[(i + remaining.Count - 1) % remaining.Count];
                var b = remaining[i];
                var c = remaining[(i + 1) % remaining.Count];

                if (Cross(points[a], points[b], points[c]) <= 0) continue;

                var empty = remaining.TrueForAll(p =>
                    p == a || p == b || p == c || !Inside(points[p], points[a], points[b], points[c]));

                if (empty)
                {
                    triangles.Add([a, b, c]);
                    ear = i;
                }
            }

            if (ear < 0) return null;
            remaining.RemoveAt(ear);
        }

        triangles.Add(remaining);
        return triangles;
    }

    private static bool Inside(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        => Cross(a, b, p) >= 0 && Cross(b, c, p) >= 0 && Cross(c, a, p) >= 0;

    // Joins neighbouring pieces while the result stays convex, so there are as few shapes as possible.
    private static void Merge(List<Vector2> points, List<List<int>> pieces)
    {
        for (var i = 0; i < pieces.Count; i++)
        {
            for (var j = i + 1; j < pieces.Count; j++)
            {
                if (Join(pieces[i], pieces[j]) is not { } joined
                    || joined.Count > ShapeDefinition.MaxPolygonVertices
                    || !IsConvex(joined.ConvertAll(k => points[k])))
                    continue;

                pieces[i] = joined;
                pieces.RemoveAt(j);
                j = i; // The piece grew, so try the others again.
            }
        }
    }

    // The outline of two pieces that share an edge, or null if they share none.
    private static List<int>? Join(List<int> first, List<int> second)
    {
        for (var i = 0; i < first.Count; i++)
        {
            var from = first[i];
            var to = first[(i + 1) % first.Count];
            var at = second.IndexOf(to);

            if (at < 0 || second[(at + 1) % second.Count] != from) continue;

            var joined = new List<int>(first.Count + second.Count - 2);
            for (var k = 1; k <= first.Count; k++)
                joined.Add(first[(i + k) % first.Count]);
            for (var k = 2; k < second.Count; k++)
                joined.Add(second[(at + k) % second.Count]);

            return joined;
        }

        return null;
    }
}
