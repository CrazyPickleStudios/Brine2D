using Brine2D.Rendering;

namespace Brine2D.Tests.Rendering;

public class SystemFontFallbacksTests
{
    [Fact]
    public void Resolve_PicksFirstExistingFontOfEachGroup()
    {
        string[][] groups =
        [
            ["a1", "a2"],
            ["b1", "b2"]
        ];
        var existing = new HashSet<string> { "a2", "b1", "b2" };

        var result = SystemFontFallbacks.Resolve(groups, existing.Contains);

        Assert.Equal(["a2", "b1"], result);
    }

    [Fact]
    public void Resolve_SkipsGroupsWithNoExistingFont()
    {
        string[][] groups =
        [
            ["a1"],
            ["b1"],
            ["c1"]
        ];

        var result = SystemFontFallbacks.Resolve(groups, path => path != "b1");

        Assert.Equal(["a1", "c1"], result);
    }

    [Fact]
    public void Resolve_NoGroups_ReturnsEmpty()
    {
        Assert.Empty(SystemFontFallbacks.Resolve([], _ => true));
    }

    [Fact]
    public void GetCandidateGroups_EveryGroupHasAtLeastOneCandidate()
    {
        var groups = SystemFontFallbacks.GetCandidateGroups();

        Assert.All(groups, group => Assert.NotEmpty(group));
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("", null)]
    [InlineData("en-US", null)]
    [InlineData("fr", null)]
    [InlineData("zh", "zh")]
    [InlineData("zh-Hans", "zh")]
    [InlineData("zh_TW", "zh")]
    [InlineData("ZH-cn", "zh")]
    [InlineData("ja", "ja")]
    [InlineData("ja-JP", "ja")]
    [InlineData("ko-KR", "ko")]
    public void GetCjkTag_MapsLanguageToScriptGroup(string? language, string? expected)
    {
        Assert.Equal(expected, SystemFontFallbacks.GetCjkTag(language));
    }

    [Theory]
    [InlineData("zh-Hant", true)]
    [InlineData("zh-TW", true)]
    [InlineData("zh-HK", true)]
    [InlineData("zh-Hans", false)]
    [InlineData("zh-CN", false)]
    [InlineData("zh", false)]
    [InlineData("ja", false)]
    [InlineData(null, false)]
    public void IsTraditionalChinese_DetectsTraditionalTags(string? language, bool expected)
    {
        Assert.Equal(expected, SystemFontFallbacks.IsTraditionalChinese(language));
    }

    [Theory]
    [InlineData("ja")]
    [InlineData("ko")]
    [InlineData("zh-Hant")]
    [InlineData("fr")]
    public void GetCandidateGroups_WithLanguage_KeepsEveryScriptGroup(string language)
    {
        var baseline = SystemFontFallbacks.GetCandidateGroups();
        var groups = SystemFontFallbacks.GetCandidateGroups(language);

        Assert.Equal(baseline.Count, groups.Count);
        Assert.Equal(
            baseline.SelectMany(g => g).Distinct().Order(),
            groups.SelectMany(g => g).Distinct().Order());
    }

    [Fact]
    public void GetCandidateGroups_UnrelatedLanguage_KeepsTheDefaultOrder()
    {
        var baseline = SystemFontFallbacks.GetCandidateGroups();
        var groups = SystemFontFallbacks.GetCandidateGroups("fr");

        Assert.Equal(baseline.Select(g => g[0]), groups.Select(g => g[0]));
    }

    [Fact]
    public void GetCandidateGroups_Japanese_PutsTheJapaneseFontFirst()
    {
        if (!OperatingSystem.IsWindows())
            return;

        var groups = SystemFontFallbacks.GetCandidateGroups("ja");

        Assert.Contains("YuGothR", groups[0][0]);
    }

    [Fact]
    public void GetCandidateGroups_Korean_PutsTheKoreanFontFirst()
    {
        if (!OperatingSystem.IsWindows())
            return;

        var groups = SystemFontFallbacks.GetCandidateGroups("ko");

        Assert.Contains("malgun", groups[0][0]);
    }

    [Fact]
    public void GetCandidateGroups_TraditionalChinese_PrefersTheTraditionalFont()
    {
        if (!OperatingSystem.IsWindows())
            return;

        var simplified = SystemFontFallbacks.GetCandidateGroups("zh-Hans");
        var traditional = SystemFontFallbacks.GetCandidateGroups("zh-Hant");

        Assert.Contains("msyh", simplified[0][0]);
        Assert.Contains("msjh", traditional[0][0]);
    }

    [Fact]
    public void Resolve_OnThisMachine_ReturnsOnlyExistingFiles()
    {
        Assert.All(SystemFontFallbacks.Resolve(), path => Assert.True(File.Exists(path)));
    }
}
