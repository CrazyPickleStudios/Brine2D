namespace Brine2D.Rendering.Text;

/// <summary>
/// Supplies the font metrics that <see cref="TextLayout"/> needs, in pixels.
/// </summary>
internal interface ITextMeasurer
{
    float MeasureWidth(ReadOnlySpan<char> text, in TextRun run);

    float GetHeight(in TextRun run);

    float GetAscent(in TextRun run);
}

/// <summary>
/// A slice of one run placed on a line.
/// </summary>
internal readonly record struct LayoutSegment(int RunIndex, int Start, int Length, float X, float Width);

internal sealed class LayoutLine
{
    public List<LayoutSegment> Segments { get; } = new();

    public float Width { get; set; }

    public float Height { get; set; }

    public float Ascent { get; set; }
}

/// <summary>
/// Reusable storage for <see cref="TextLayout.Build"/> so that laying out text every frame does not allocate.
/// The lines it returns are valid only until the next build that uses the same scratch.
/// </summary>
internal sealed class TextLayoutScratch
{
    private readonly List<LayoutLine> _pool = new();
    private int _used;

    public List<LayoutLine> Lines { get; } = new();

    public List<LayoutSegment> Segments { get; } = new();

    public void Reset()
    {
        Lines.Clear();
        Segments.Clear();
        _used = 0;
    }

    public LayoutLine RentLine()
    {
        if (_used == _pool.Count)
            _pool.Add(new LayoutLine());

        var line = _pool[_used++];
        line.Segments.Clear();
        return line;
    }
}

/// <summary>
/// Breaks styled runs into lines, honoring hard newlines and an optional maximum width.
/// </summary>
internal static class TextLayout
{
    public static List<LayoutLine> Build(
        IReadOnlyList<TextRun> runs,
        float? maxWidth,
        float lineSpacing,
        ITextMeasurer measurer,
        TextLayoutScratch? scratch = null)
    {
        scratch?.Reset();
        var builder = new Builder(runs, maxWidth, lineSpacing, measurer, scratch);
        return builder.Run();
    }

    public static float TotalHeight(IReadOnlyList<LayoutLine> lines)
    {
        float total = 0f;
        for (int i = 0; i < lines.Count; i++)
            total += lines[i].Height;

        return total;
    }

    public static float WidestLine(IReadOnlyList<LayoutLine> lines)
    {
        float widest = 0f;
        for (int i = 0; i < lines.Count; i++)
            widest = MathF.Max(widest, lines[i].Width);

        return widest;
    }

    private struct Builder
    {
        private readonly IReadOnlyList<TextRun> _runs;
        private readonly float? _maxWidth;
        private readonly float _lineSpacing;
        private readonly ITextMeasurer _measurer;
        private readonly TextLayoutScratch? _scratch;
        private readonly List<LayoutLine> _lines;
        private readonly List<LayoutSegment> _segments;

        private float _committedWidth;
        private float _openWidth;
        private int _openRun;
        private int _openStart;
        private int _openEnd;
        private float _lineHeight;
        private float _lineAscent;
        private bool _lineClosedBySplit;

        public Builder(
            IReadOnlyList<TextRun> runs,
            float? maxWidth,
            float lineSpacing,
            ITextMeasurer measurer,
            TextLayoutScratch? scratch)
        {
            _runs = runs;
            _maxWidth = maxWidth;
            _lineSpacing = lineSpacing;
            _measurer = measurer;
            _scratch = scratch;
            _lines = scratch?.Lines ?? new List<LayoutLine>();
            _segments = scratch?.Segments ?? new List<LayoutSegment>();
            _openRun = -1;
        }

        public List<LayoutLine> Run()
        {
            bool any = false;

            for (int runIndex = 0; runIndex < _runs.Count; runIndex++)
            {
                var run = _runs[runIndex];
                string text = run.Text;
                if (string.IsNullOrEmpty(text))
                    continue;

                any = true;
                NoteRun(runIndex);
                int position = 0;

                while (position < text.Length)
                {
                    if (text[position] == '\n')
                    {
                        // A piece cut from an over-long word already ended its line.
                        if (!_lineClosedBySplit)
                        {
                            FinishLine(trimEnd: false);
                            NoteRun(runIndex);
                        }

                        _lineClosedBySplit = false;
                        position++;
                        continue;
                    }

                    var remaining = text.AsSpan(position);
                    int length = TextSegmenter.NextSegmentLength(remaining);
                    int consumed = length;

                    if (length > 0 && text[position + length - 1] == '\r')
                        length--;

                    if (length == 0)
                    {
                        position += Math.Max(consumed, 1);
                        continue;
                    }

                    var unit = text.AsSpan(position, length);

                    if (_maxWidth.HasValue)
                    {
                        float fitWidth = _measurer.MeasureWidth(unit.TrimEnd(), run);
                        bool lineHasContent = _segments.Count > 0 || _openEnd > _openStart;

                        if (lineHasContent && _committedWidth + _openWidth + fitWidth > _maxWidth.Value)
                        {
                            FinishLine(trimEnd: true);
                            NoteRun(runIndex);
                            lineHasContent = false;
                        }

                        if (!lineHasContent && fitWidth > _maxWidth.Value)
                        {
                            int prefix = LongestFittingPrefix(unit, run, _maxWidth.Value);
                            Append(runIndex, position, prefix, _measurer.MeasureWidth(unit[..prefix], run));
                            FinishLine(trimEnd: false);
                            NoteRun(runIndex);
                            _lineClosedBySplit = true;
                            position += prefix;
                            if (prefix == length)
                                position += consumed - length;

                            continue;
                        }
                    }

                    Append(runIndex, position, length, _measurer.MeasureWidth(unit, run));
                    position += consumed;
                }
            }

            if (!any)
                return _lines;

            if (!_lineClosedBySplit)
                FinishLine(trimEnd: false);

            return _lines;
        }

        private void NoteRun(int runIndex)
        {
            var run = _runs[runIndex];
            _lineHeight = MathF.Max(_lineHeight, _measurer.GetHeight(run));
            _lineAscent = MathF.Max(_lineAscent, _measurer.GetAscent(run));
        }

        private void Append(int runIndex, int start, int length, float width)
        {
            NoteRun(runIndex);
            _lineClosedBySplit = false;

            if (_openRun != runIndex || _openEnd != start)
            {
                CloseSegment(trimEnd: false);
                _openRun = runIndex;
                _openStart = start;
                _openWidth = 0f;
            }

            _openEnd = start + length;
            _openWidth += width;
        }

        private void CloseSegment(bool trimEnd)
        {
            if (_openRun >= 0 && _openEnd > _openStart)
            {
                var run = _runs[_openRun];
                var slice = run.Text.AsSpan(_openStart, _openEnd - _openStart);
                if (trimEnd)
                    slice = slice.TrimEnd();

                if (slice.Length > 0)
                {
                    float width = _measurer.MeasureWidth(slice, run);
                    _segments.Add(new LayoutSegment(_openRun, _openStart, slice.Length, _committedWidth, width));
                    _committedWidth += width;
                }
            }

            _openRun = -1;
            _openStart = 0;
            _openEnd = 0;
            _openWidth = 0f;
        }

        private void FinishLine(bool trimEnd)
        {
            CloseSegment(trimEnd);

            var line = _scratch?.RentLine() ?? new LayoutLine();
            line.Width = _committedWidth;
            line.Height = _lineHeight * _lineSpacing;
            line.Ascent = _lineAscent;
            line.Segments.AddRange(_segments);
            _lines.Add(line);

            _segments.Clear();
            _committedWidth = 0f;
            _lineHeight = 0f;
            _lineAscent = 0f;
        }

        private int LongestFittingPrefix(ReadOnlySpan<char> unit, in TextRun run, float maxWidth)
        {
            var boundaries = new List<int>();
            int offset = 0;
            foreach (var rune in unit.EnumerateRunes())
            {
                offset += rune.Utf16SequenceLength;
                boundaries.Add(offset);
            }

            int low = 0;
            int high = boundaries.Count - 1;
            int best = 0;

            while (low <= high)
            {
                int mid = (low + high) / 2;
                if (_measurer.MeasureWidth(unit[..boundaries[mid]], run) <= maxWidth)
                {
                    best = mid;
                    low = mid + 1;
                }
                else
                {
                    high = mid - 1;
                }
            }

            return boundaries[best];
        }
    }
}
