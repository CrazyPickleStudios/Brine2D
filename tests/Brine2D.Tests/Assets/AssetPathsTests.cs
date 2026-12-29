using Brine2D.Assets;

namespace Brine2D.Tests.Assets;

public class AssetPathsTests
{
    private static readonly string BaseDirectory = Path.Combine(Path.GetTempPath(), "brine2d-base");

    [Fact]
    public void Resolve_RelativePath_IsCombinedWithBaseDirectory()
    {
        var resolved = AssetPaths.Resolve(Path.Combine("assets", "ui", "startButton.png"), BaseDirectory);

        Assert.Equal(Path.Combine(BaseDirectory, "assets", "ui", "startButton.png"), resolved);
    }

    [Fact]
    public void Resolve_ForwardSlashRelativePath_IsCombinedWithBaseDirectory()
    {
        var resolved = AssetPaths.Resolve("assets/ui/startButton.png", BaseDirectory);

        Assert.StartsWith(BaseDirectory, resolved);
        Assert.EndsWith("startButton.png", resolved);
    }

    [Fact]
    public void Resolve_RootedPath_IsReturnedUnchanged()
    {
        var rooted = Path.Combine(Path.GetTempPath(), "elsewhere", "hero.png");

        Assert.Equal(rooted, AssetPaths.Resolve(rooted, BaseDirectory));
    }

    [Fact]
    public void Resolve_WithoutBaseDirectory_UsesAppContextBaseDirectory()
    {
        var resolved = AssetPaths.Resolve("assets/hero.png");

        Assert.StartsWith(AppContext.BaseDirectory, resolved);
    }

    [Fact]
    public void Resolve_NullPath_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => AssetPaths.Resolve(null!, BaseDirectory));
    }

    [Fact]
    public void Resolve_EmptyBaseDirectory_Throws()
    {
        Assert.Throws<ArgumentException>(() => AssetPaths.Resolve("a.png", string.Empty));
    }
}
