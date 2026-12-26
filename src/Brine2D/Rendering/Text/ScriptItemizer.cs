using System.Globalization;
using System.Text;

namespace Brine2D.Rendering.Text;

/// <summary>A stretch of text that can be shaped as one unit.</summary>
internal readonly record struct ScriptRun(int Start, int Length, bool ForceLeftToRight = false);

/// <summary>
/// Splits a line into runs of one script. SDL_ttf shapes a string with a single script and direction, taken
/// from its first letter, so Devanagari after Latin would otherwise be shaped as Latin.
/// Only scripts that need their own shaping are told apart; Latin, Greek, Cyrillic, CJK and the rest share a run.
/// This is a simplified form of the Unicode bidirectional algorithm: it has no embedding levels or bracket pairing.
/// </summary>
internal static class ScriptItemizer
{
    private const int Common = 0;
    private const int Number = -1;
    private const int Simple = 1;
    private const int Hebrew = 2;
    private const int Arabic = 3;
    private const int Syriac = 4;
    private const int Thaana = 5;
    private const int NKo = 6;

    private const char FirstComplexChar = '\u0590';

    private static readonly (int First, int Last, int Script)[] ComplexRanges =
    [
        (0x0590, 0x05FF, Hebrew),
        (0x0600, 0x06FF, Arabic),
        (0x0700, 0x074F, Syriac),
        (0x0750, 0x077F, Arabic),
        (0x0780, 0x07BF, Thaana),
        (0x07C0, 0x07FF, NKo),
        (0x0870, 0x08FF, Arabic),
        (0x0900, 0x097F, 10), // Devanagari
        (0x0980, 0x09FF, 11), // Bengali
        (0x0A00, 0x0A7F, 12), // Gurmukhi
        (0x0A80, 0x0AFF, 13), // Gujarati
        (0x0B00, 0x0B7F, 14), // Oriya
        (0x0B80, 0x0BFF, 15), // Tamil
        (0x0C00, 0x0C7F, 16), // Telugu
        (0x0C80, 0x0CFF, 17), // Kannada
        (0x0D00, 0x0D7F, 18), // Malayalam
        (0x0D80, 0x0DFF, 19), // Sinhala
        (0x0E00, 0x0E7F, 20), // Thai
        (0x0E80, 0x0EFF, 21), // Lao
        (0x0F00, 0x0FFF, 22), // Tibetan
        (0x1000, 0x109F, 23), // Myanmar
        (0x1780, 0x17FF, 24), // Khmer
        (0x1800, 0x18AF, 25), // Mongolian
        (0xFB1D, 0xFB4F, Hebrew),
        (0xFB50, 0xFDFF, Arabic),
        (0xFE70, 0xFEFC, Arabic)
    ];

    /// <summary>
    /// Returns the runs of <paramref name="text"/> in the order they appear on screen, left to right, or
    /// <see langword="null"/> when the text has no script that needs separating and can be shaped whole.
    /// </summary>
    public static List<ScriptRun>? Itemize(ReadOnlySpan<char> text)
    {
        if (text.IndexOfAnyInRange(FirstComplexChar, char.MaxValue) < 0)
            return null;

        var units = Classify(text, out bool hasComplex);
        if (!hasComplex)
            return null;

        bool baseRightToLeft = units.Find(unit => unit.Script > Common) is { Script: var first } && IsRightToLeft(first);

        ResolveNumbers(units, baseRightToLeft);
        ResolveCommon(units, baseRightToLeft);

        var runs = new List<(ScriptRun Run, int Script)>();

        foreach (var unit in units)
        {
            if (runs.Count > 0 && runs[^1].Script == unit.Script)
                runs[^1] = (runs[^1].Run with { Length = runs[^1].Run.Length + unit.Length }, unit.Script);
            else
                runs.Add((new ScriptRun(unit.Start, unit.Length, unit.Script == Number), unit.Script));
        }

        MarkDigitLedRuns(text, runs);
        Reorder(runs, baseRightToLeft);
        return SplitRightToLeftWords(text, runs);
    }

    // SDL_ttf takes a run's direction from its first letter or digit, and Arabic-Indic digits count as Arabic.
    // A run in another script that starts with them, like a lone number, would otherwise come out reversed.
    private static void MarkDigitLedRuns(ReadOnlySpan<char> text, List<(ScriptRun Run, int Script)> runs)
    {
        for (int i = 0; i < runs.Count; i++)
        {
            var (run, script) = runs[i];
            if (run.ForceLeftToRight || IsRightToLeft(script))
                continue;

            if (StartsWithRightToLeftDigit(text.Slice(run.Start, run.Length)))
                runs[i] = (run with { ForceLeftToRight = true }, script);
        }
    }

    private static bool StartsWithRightToLeftDigit(ReadOnlySpan<char> text)
    {
        foreach (var rune in text.EnumerateRunes())
        {
            if (Rune.GetUnicodeCategory(rune) == UnicodeCategory.DecimalDigitNumber && IsRightToLeft(GetScript(rune)))
                return true;

            if (Rune.IsLetter(rune) || Rune.IsDigit(rune))
                return false;
        }

        return false;
    }

    // SDL_ttf puts a space on the wrong side of a right-to-left word drawn from a fallback font, so the words
    // and spaces of those runs are handed over one at a time, already in screen order.
    private static List<ScriptRun> SplitRightToLeftWords(ReadOnlySpan<char> text, List<(ScriptRun Run, int Script)> runs)
    {
        var result = new List<ScriptRun>(runs.Count);

        foreach (var (run, script) in runs)
        {
            if (!IsRightToLeft(script))
            {
                result.Add(run);
                continue;
            }

            for (int end = run.Start + run.Length; end > run.Start;)
            {
                bool space = char.IsWhiteSpace(text[end - 1]);
                int start = end - 1;
                while (start > run.Start && char.IsWhiteSpace(text[start - 1]) == space)
                    start--;

                result.Add(new ScriptRun(start, end - start));
                end = start;
            }
        }

        return result;
    }

    private static List<Unit> Classify(ReadOnlySpan<char> text, out bool hasComplex)
    {
        var units = new List<Unit>(text.Length);
        hasComplex = false;

        for (int position = 0; position < text.Length;)
        {
            Rune.DecodeFromUtf16(text[position..], out var rune, out int length);

            int script = GetScript(rune);
            hasComplex |= script > Simple;

            var category = Rune.GetUnicodeCategory(rune);

            // Joiners, variation selectors and combining marks belong to whatever they follow.
            bool attaches = script <= Simple && category is UnicodeCategory.Format
                or UnicodeCategory.NonSpacingMark or UnicodeCategory.EnclosingMark;

            if (attaches && units.Count > 0)
            {
                units[^1] = units[^1] with { Length = units[^1].Length + length };
                position += length;
                continue;
            }

            bool isDigit = category == UnicodeCategory.DecimalDigitNumber;

            if (isDigit && (script <= Simple || IsRightToLeft(script)))
                script = Number;
            else if (rune.Value is 0x0964 or 0x0965) // Danda, shared by several Indic scripts
                script = Common;
            else if (script == Simple && !Rune.IsLetter(rune) && category != UnicodeCategory.SpacingCombiningMark)
                script = Common;

            units.Add(new Unit(position, length, script));
            position += length;
        }

        return units;
    }

    // In left-to-right text a number is only kept apart when it follows right-to-left text.
    private static void ResolveNumbers(List<Unit> units, bool baseRightToLeft)
    {
        int lastStrong = Common;

        for (int i = 0; i < units.Count; i++)
        {
            if (units[i].Script > Common)
                lastStrong = units[i].Script;
            else if (units[i].Script == Number && !baseRightToLeft && !IsRightToLeft(lastStrong))
                units[i] = units[i] with { Script = Common };
        }
    }

    // Spaces and punctuation join the run beside them; between two directions they follow the base direction.
    private static void ResolveCommon(List<Unit> units, bool baseRightToLeft)
    {
        int baseScript = baseRightToLeft ? units.Find(unit => IsRightToLeft(unit.Script)).Script : Simple;

        for (int i = 0; i < units.Count; i++)
        {
            if (units[i].Script != Common)
                continue;

            int end = i;
            while (end < units.Count && units[end].Script == Common)
                end++;

            int before = i > 0 ? NeighbourScript(units, i - 1, baseRightToLeft) : Common;
            int after = end < units.Count ? NeighbourScript(units, end, baseRightToLeft) : Common;
            int script = PickNeighbour(before, after, baseRightToLeft, baseScript);

            for (; i < end; i++)
                units[i] = units[i] with { Script = script };

            i--;
        }
    }

    // A number with right-to-left text on both sides counts as right-to-left for the spaces around it.
    private static int NeighbourScript(List<Unit> units, int index, bool baseRightToLeft)
    {
        int script = units[index].Script;
        if (script != Number)
            return script;

        int previous = units.FindLastIndex(index, unit => unit.Script > Common);
        int next = units.FindIndex(index, unit => unit.Script > Common);

        bool enclosed = previous >= 0 && IsRightToLeft(units[previous].Script) &&
                        (next >= 0 ? IsRightToLeft(units[next].Script) : baseRightToLeft);

        return enclosed ? units[previous].Script : script;
    }

    private static int PickNeighbour(int before, int after, bool baseRightToLeft, int baseScript)
    {
        if (before == Common || after == Common)
        {
            int only = before == Common ? after : before;
            if (only == Common)
                return baseScript;

            return !baseRightToLeft || IsRightToLeft(only) ? only : baseScript;
        }

        if (IsRightToLeft(before) == IsRightToLeft(after))
            return !baseRightToLeft || IsRightToLeft(before) ? before : baseScript;

        return IsRightToLeft(before) == baseRightToLeft ? before : after;
    }

    private static void Reorder(List<(ScriptRun Run, int Script)> runs, bool baseRightToLeft)
    {
        if (baseRightToLeft)
        {
            // Mirror the line, then put each left-to-right stretch back in reading order.
            runs.Reverse();

            for (int start = 0; start < runs.Count; start++)
            {
                int end = start;
                while (end < runs.Count && !IsRightToLeft(runs[end].Script))
                    end++;

                if (end - start > 1)
                    runs.Reverse(start, end - start);

                start = end;
            }

            return;
        }

        // Mirror each stretch that begins and ends right-to-left, with only numbers in between.
        for (int start = 0; start < runs.Count; start++)
        {
            if (!IsRightToLeft(runs[start].Script))
                continue;

            int last = start;
            for (int i = start + 1; i < runs.Count && (runs[i].Script == Number || IsRightToLeft(runs[i].Script)); i++)
            {
                if (IsRightToLeft(runs[i].Script))
                    last = i;
            }

            runs.Reverse(start, last - start + 1);
            start = last;
        }
    }

    private static bool IsRightToLeft(int script) => script is >= Hebrew and <= NKo;

    private static int GetScript(Rune rune)
    {
        if (rune.Value < FirstComplexChar)
            return Simple;

        foreach (var (first, last, script) in ComplexRanges)
        {
            if (rune.Value >= first && rune.Value <= last)
                return script;
        }

        return Simple;
    }

    private record struct Unit(int Start, int Length, int Script);
}
