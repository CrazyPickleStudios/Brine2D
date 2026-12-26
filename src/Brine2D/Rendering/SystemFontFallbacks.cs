namespace Brine2D.Rendering;

/// <summary>
/// Locates fonts that ship with the operating system so scripts missing from the embedded default
/// font (CJK, Arabic, Hebrew, Thai, other Indic scripts, symbols, emoji) can still be drawn.
/// </summary>
internal static class SystemFontFallbacks
{
    public static IReadOnlyList<string> Resolve(string? language = null)
    {
        return Resolve(GetCandidateGroups(language), File.Exists);
    }

    /// <summary>
    /// Picks the first existing file of every group, preserving group order.
    /// </summary>
    internal static IReadOnlyList<string> Resolve(IEnumerable<string[]> groups, Func<string, bool> fileExists)
    {
        var resolved = new List<string>();

        foreach (var group in groups)
        {
            foreach (var path in group)
            {
                if (!fileExists(path))
                    continue;

                resolved.Add(path);
                break;
            }
        }

        return resolved;
    }

    internal static IReadOnlyList<string[]> GetCandidateGroups(string? language = null)
    {
        var groups = GetScriptGroups();
        var tag = GetCjkTag(language);
        if (tag == null)
            return groups.Select(group => group.Paths).ToList();

        bool traditional = IsTraditionalChinese(language);
        var ordered = groups
            .OrderBy(group => group.Tag == tag ? 0 : 1)
            .Select(group => traditional && group.Tag == "zh" && group.TraditionalPaths != null
                ? group.TraditionalPaths
                : group.Paths);

        return ordered.ToList();
    }

    /// <summary>
    /// Maps a BCP 47 tag to the CJK script group whose system font should be tried first,
    /// or <see langword="null"/> when the language is not Chinese, Japanese or Korean.
    /// </summary>
    internal static string? GetCjkTag(string? language)
    {
        if (string.IsNullOrWhiteSpace(language))
            return null;

        var primary = language.AsSpan().Trim();
        int separator = primary.IndexOfAny('-', '_');
        if (separator >= 0)
            primary = primary[..separator];

        if (primary.Equals("zh", StringComparison.OrdinalIgnoreCase))
            return "zh";

        if (primary.Equals("ja", StringComparison.OrdinalIgnoreCase))
            return "ja";

        return primary.Equals("ko", StringComparison.OrdinalIgnoreCase) ? "ko" : null;
    }

    internal static bool IsTraditionalChinese(string? language)
    {
        if (GetCjkTag(language) != "zh")
            return false;

        var value = language!;
        return value.Contains("Hant", StringComparison.OrdinalIgnoreCase)
               || value.EndsWith("-TW", StringComparison.OrdinalIgnoreCase)
               || value.EndsWith("-HK", StringComparison.OrdinalIgnoreCase)
               || value.EndsWith("-MO", StringComparison.OrdinalIgnoreCase);
    }

    private static IReadOnlyList<ScriptGroup> GetScriptGroups()
    {
        if (OperatingSystem.IsWindows())
        {
            var fonts = Environment.GetFolderPath(Environment.SpecialFolder.Fonts);
            return
            [
                new("zh", [Path.Combine(fonts, "msyh.ttc"), Path.Combine(fonts, "msjh.ttc")],
                    [Path.Combine(fonts, "msjh.ttc"), Path.Combine(fonts, "msyh.ttc")]),
                new("ja", [Path.Combine(fonts, "YuGothR.ttc"), Path.Combine(fonts, "meiryo.ttc"), Path.Combine(fonts, "msgothic.ttc")]),
                new("ko", [Path.Combine(fonts, "malgun.ttf")]),
                new("emoji", [Path.Combine(fonts, "seguiemj.ttf")]),
                new("symbols", [Path.Combine(fonts, "seguisym.ttf")]),
                new("rtl", [Path.Combine(fonts, "segoeui.ttf"), Path.Combine(fonts, "tahoma.ttf")]),
                new("thai", [Path.Combine(fonts, "LeelawUI.ttf"), Path.Combine(fonts, "tahoma.ttf")]),
                new("indic", [Path.Combine(fonts, "Nirmala.ttc"), Path.Combine(fonts, "Nirmala.ttf")])
            ];
        }

        if (OperatingSystem.IsMacOS())
        {
            return
            [
                new("zh", ["/System/Library/Fonts/PingFang.ttc", "/System/Library/Fonts/Hiragino Sans GB.ttc"]),
                new("ja", ["/System/Library/Fonts/\u30D2\u30E9\u30AE\u30CE\u89D2\u30B4\u30B7\u30C3\u30AF W3.ttc"]),
                new("ko", ["/System/Library/Fonts/AppleSDGothicNeo.ttc"]),
                new("emoji", ["/System/Library/Fonts/Apple Color Emoji.ttc"]),
                new("symbols", ["/System/Library/Fonts/Apple Symbols.ttf"]),
                new("arabic", ["/System/Library/Fonts/GeezaPro.ttc"]),
                new("hebrew", ["/System/Library/Fonts/ArialHB.ttc", "/System/Library/Fonts/SFHebrew.ttf"]),
                new("thai", ["/System/Library/Fonts/ThonburiUI.ttc", "/System/Library/Fonts/Supplemental/Thonburi.ttc"]),
                new("indic", ["/System/Library/Fonts/Kohinoor.ttc"])
            ];
        }

        if (OperatingSystem.IsLinux())
        {
            return
            [
                new("cjk",
                [
                    "/usr/share/fonts/opentype/noto/NotoSansCJK-Regular.ttc",
                    "/usr/share/fonts/noto-cjk/NotoSansCJK-Regular.ttc",
                    "/usr/share/fonts/google-noto-cjk/NotoSansCJK-Regular.ttc",
                    "/usr/share/fonts/truetype/noto/NotoSansCJK-Regular.ttc",
                    "/usr/share/fonts/truetype/wqy/wqy-microhei.ttc",
                    "/usr/share/fonts/truetype/droid/DroidSansFallbackFull.ttf"
                ]),
                new("emoji",
                [
                    "/usr/share/fonts/truetype/noto/NotoColorEmoji.ttf",
                    "/usr/share/fonts/noto/NotoColorEmoji.ttf"
                ]),
                new("symbols",
                [
                    "/usr/share/fonts/truetype/noto/NotoSansSymbols2-Regular.ttf",
                    "/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf"
                ]),
                new("arabic",
                [
                    "/usr/share/fonts/truetype/noto/NotoSansArabic-Regular.ttf",
                    "/usr/share/fonts/noto/NotoSansArabic-Regular.ttf",
                    "/usr/share/fonts/google-noto/NotoSansArabic-Regular.ttf"
                ]),
                new("hebrew",
                [
                    "/usr/share/fonts/truetype/noto/NotoSansHebrew-Regular.ttf",
                    "/usr/share/fonts/noto/NotoSansHebrew-Regular.ttf",
                    "/usr/share/fonts/google-noto/NotoSansHebrew-Regular.ttf"
                ]),
                new("thai",
                [
                    "/usr/share/fonts/truetype/noto/NotoSansThai-Regular.ttf",
                    "/usr/share/fonts/noto/NotoSansThai-Regular.ttf",
                    "/usr/share/fonts/google-noto/NotoSansThai-Regular.ttf"
                ])
            ];
        }

        return [];
    }

    private sealed record ScriptGroup(string Tag, string[] Paths, string[]? TraditionalPaths = null);
}
