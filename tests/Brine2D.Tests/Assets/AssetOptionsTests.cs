using Brine2D.Assets;

namespace Brine2D.Tests.Assets;

public class AssetOptionsTests
{
    [Fact]
    public void EffectiveBasePath_Default_IsAppContextBaseDirectory()
    {
        Assert.Equal(AppContext.BaseDirectory, new AssetOptions().EffectiveBasePath);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void EffectiveBasePath_BlankValue_IsAppContextBaseDirectory(string basePath)
    {
        Assert.Equal(AppContext.BaseDirectory, new AssetOptions { BasePath = basePath }.EffectiveBasePath);
    }

    [Fact]
    public void EffectiveBasePath_RelativeValue_ResolvesAgainstAppContextBaseDirectory()
    {
        var options = new AssetOptions { BasePath = "Content" };

        Assert.Equal(Path.Combine(AppContext.BaseDirectory, "Content"), options.EffectiveBasePath);
    }

    [Fact]
    public void EffectiveBasePath_RootedValue_IsUsedAsGiven()
    {
        var rooted = Path.Combine(Path.GetTempPath(), "brine2d-content");

        Assert.Equal(rooted, new AssetOptions { BasePath = rooted }.EffectiveBasePath);
    }

    [Fact]
    public void Resolve_WithOptions_UsesConfiguredBasePath()
    {
        var rooted = Path.Combine(Path.GetTempPath(), "brine2d-content");
        var options = new AssetOptions { BasePath = rooted };

        Assert.Equal(Path.Combine(rooted, "hero.png"), AssetPaths.Resolve("hero.png", options));
    }

    [Fact]
    public void Resolve_WithOptions_RootedAssetPathIgnoresBasePath()
    {
        var asset = Path.Combine(Path.GetTempPath(), "elsewhere", "hero.png");
        var options = new AssetOptions { BasePath = Path.Combine(Path.GetTempPath(), "brine2d-content") };

        Assert.Equal(asset, AssetPaths.Resolve(asset, options));
    }

    [Fact]
    public void Resolve_WithNullOptions_UsesAppContextBaseDirectory()
    {
        Assert.Equal(
            Path.Combine(AppContext.BaseDirectory, "hero.png"),
            AssetPaths.Resolve("hero.png", (AssetOptions?)null));
    }
}
