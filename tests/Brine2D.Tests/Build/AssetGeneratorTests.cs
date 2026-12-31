using System.Diagnostics;
using FluentAssertions;

namespace Brine2D.Tests.Build;

public sealed class AssetGeneratorFixture : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "b2d-assetgen-" + Guid.NewGuid().ToString("N"));

    public AssetGeneratorFixture()
    {
        Directory.CreateDirectory(_root);

        var files = new[]
        {
            "coin.png",
            "coin.ogg",
            "my-sprite.png",
            "my_sprite.png",
            "player.png",
            "player/idle.png",
            "enemies/player.png",
            "hero/player.png",
            "images/images.png",
            "images/logo.png",
            "v1.2/a.png",
            "assets.png",
            "ui/font.ttf",
            "maps/level1.tmj",
            "maps/terrain.tsj",
            "shaders/sprite.hlsl"
        };

        foreach (var file in files)
        {
            var path = Path.Combine(_root, "assets", file.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllBytes(path, []);
        }

        var targets = FindTargets();
        File.WriteAllText(Path.Combine(_root, "Gen.csproj"), $"""
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>
                <TargetFramework>net10.0</TargetFramework>
                <Nullable>enable</Nullable>
                <RootNamespace>Gen</RootNamespace>
                <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
              </PropertyGroup>
              <Import Project="{targets}" />
            </Project>
            """);

        var startInfo = new ProcessStartInfo("dotnet", "build -nologo -v:q -nodeReuse:false -p:UseSharedCompilation=false")
        {
            WorkingDirectory = _root,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        startInfo.Environment["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1";
        startInfo.Environment["DOTNET_NOLOGO"] = "1";

        using var process = Process.Start(startInfo)!;
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        process.WaitForExit();
        BuildOutput = stdout.Result + stderr.Result;
        BuildSucceeded = process.ExitCode == 0;

        var generated = Directory.GetFiles(_root, "Brine2D.Assets.generated.cs", SearchOption.AllDirectories);
        Generated = generated.Length > 0 ? File.ReadAllText(generated[0]) : string.Empty;
    }

    public bool BuildSucceeded { get; }

    public string BuildOutput { get; }

    public string Generated { get; }

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    private static string FindTargets()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            var candidate = Path.Combine(dir.FullName, "src", "Brine2D.Build", "Brine2D.Build.targets");
            if (File.Exists(candidate))
                return candidate;
            dir = dir.Parent;
        }

        throw new FileNotFoundException("Brine2D.Build.targets not found above " + AppContext.BaseDirectory);
    }
}

public class AssetGeneratorTests : IClassFixture<AssetGeneratorFixture>
{
    private readonly AssetGeneratorFixture _fixture;

    public AssetGeneratorTests(AssetGeneratorFixture fixture) => _fixture = fixture;

    [Fact]
    public void GeneratedFile_WithNameCollisions_Compiles()
    {
        _fixture.BuildSucceeded.Should().BeTrue(_fixture.BuildOutput);
    }

    [Fact]
    public void SameNameDifferentExtension_GetsExtensionSuffix()
    {
        _fixture.Generated.Should().Contain("public const string CoinPng = \"assets/coin.png\";");
        _fixture.Generated.Should().Contain("public const string CoinOgg = \"assets/coin.ogg\";");
    }

    [Fact]
    public void SameIdentifierAfterSanitising_GetsNumericSuffix()
    {
        _fixture.Generated.Should().Contain("public const string MySpritePng = \"assets/my-sprite.png\";");
        _fixture.Generated.Should().Contain("public const string MySpritePng2 = \"assets/my_sprite.png\";");
    }

    [Fact]
    public void FileAndFolderWithSameName_FolderKeepsName_FileGetsExtensionSuffix()
    {
        _fixture.Generated.Should().Contain("public static class Player");
        _fixture.Generated.Should().Contain("public const string PlayerPng = \"assets/player.png\";");
        _fixture.Generated.Should().Contain("public const string Idle = \"assets/player/idle.png\";");
    }

    [Fact]
    public void SameFileNameInDifferentFolders_KeepsPlainNames()
    {
        _fixture.Generated.Should().Contain("public const string Player = \"assets/enemies/player.png\";");
        _fixture.Generated.Should().Contain("public const string Player = \"assets/hero/player.png\";");
    }

    [Fact]
    public void FileNamedLikeEnclosingFolder_GetsExtensionSuffix()
    {
        _fixture.Generated.Should().Contain("public const string ImagesPng = \"assets/images/images.png\";");
        _fixture.Generated.Should().Contain("public const string Logo = \"assets/images/logo.png\";");
    }

    [Fact]
    public void FileNamedLikeGeneratedClass_GetsExtensionSuffix()
    {
        _fixture.Generated.Should().Contain("public const string AssetsPng = \"assets/assets.png\";");
    }

    [Fact]
    public void FolderNameWithDot_KeepsAllSegments()
    {
        _fixture.Generated.Should().Contain("public static class V12");
        _fixture.Generated.Should().Contain("public const string A = \"assets/v1.2/a.png\";");
    }

    [Fact]
    public void UncontestedFiles_KeepPlainNames()
    {
        _fixture.Generated.Should().Contain("public const string Font = \"assets/ui/font.ttf\";");
    }

    [Fact]
    public void TiledMapsTilesetsAndShaders_AreIncluded()
    {
        _fixture.Generated.Should().Contain("public const string Level1 = \"assets/maps/level1.tmj\";");
        _fixture.Generated.Should().Contain("public const string Terrain = \"assets/maps/terrain.tsj\";");
        _fixture.Generated.Should().Contain("public const string Sprite = \"assets/shaders/sprite.hlsl\";");
    }
}

public sealed class AssetGeneratorIncrementalTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "b2d-assetinc-" + Guid.NewGuid().ToString("N"));

    private string _lastOutput = string.Empty;


    public AssetGeneratorIncrementalTests()
    {
        Directory.CreateDirectory(Path.Combine(_root, "assets"));
        File.WriteAllBytes(Path.Combine(_root, "assets", "a.png"), []);
        File.WriteAllBytes(Path.Combine(_root, "assets", "b.png"), []);

        File.WriteAllText(Path.Combine(_root, "Gen.csproj"), $"""
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>
                <TargetFramework>net10.0</TargetFramework>
                <Nullable>enable</Nullable>
                <RootNamespace>Gen</RootNamespace>
                <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
                <Brine2DAssetsOutputFile>obj/Brine2D.Assets.generated.cs</Brine2DAssetsOutputFile>
              </PropertyGroup>
              <Import Project="{FindTargets()}" />
            </Project>
            """);

        WriteSource("A");
    }

    private string GeneratedPath => Path.Combine(_root, "obj", "Brine2D.Assets.generated.cs");

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    [Fact]
    public void AssetCopiedWithOldTimestamp_IsGenerated()
    {
        Build().Should().BeTrue();

        var path = Path.Combine(_root, "assets", "c.png");
        File.WriteAllBytes(path, []);
        File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddDays(-30));
        WriteSource("C");

        Build().Should().BeTrue(_lastOutput);
        File.ReadAllText(GeneratedPath).Should().Contain("public const string C = \"assets/c.png\";");
    }

    [Fact]
    public void AssetDeleted_IsRemovedFromGeneratedFile()
    {
        Build().Should().BeTrue();
        File.ReadAllText(GeneratedPath).Should().Contain("public const string B = \"assets/b.png\";");

        File.Delete(Path.Combine(_root, "assets", "b.png"));

        Build().Should().BeTrue(_lastOutput);
        File.ReadAllText(GeneratedPath).Should().NotContain("assets/b.png");
    }

    [Fact]
    public void AssetRenamed_UpdatesGeneratedFile()
    {
        Build().Should().BeTrue();

        File.Move(Path.Combine(_root, "assets", "b.png"), Path.Combine(_root, "assets", "renamed.png"));

        Build().Should().BeTrue(_lastOutput);
        var generated = File.ReadAllText(GeneratedPath);
        generated.Should().Contain("public const string Renamed = \"assets/renamed.png\";");
        generated.Should().NotContain("assets/b.png");
    }

    [Fact]
    public void RebuildWithNoAssetChanges_LeavesGeneratedFileUntouchedAndStillCompiles()
    {
        Build().Should().BeTrue();
        var written = File.GetLastWriteTimeUtc(GeneratedPath);

        WriteSource("B");

        Build().Should().BeTrue(_lastOutput);
        File.GetLastWriteTimeUtc(GeneratedPath).Should().Be(written);
    }

    private void WriteSource(string constant)
    {
        File.WriteAllText(Path.Combine(_root, "Use.cs"), $"namespace Gen; public static class Use {{ public const string Value = Assets.{constant}; }}");
    }

    private bool Build()
    {
        var startInfo = new ProcessStartInfo("dotnet", "build -nologo -v:q -nodeReuse:false -p:UseSharedCompilation=false")
        {
            WorkingDirectory = _root,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        startInfo.Environment["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1";
        startInfo.Environment["DOTNET_NOLOGO"] = "1";

        using var process = Process.Start(startInfo)!;
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        process.WaitForExit();
        _lastOutput = stdout.Result + stderr.Result;
        return process.ExitCode == 0;
    }

    private static string FindTargets()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            var candidate = Path.Combine(dir.FullName, "src", "Brine2D.Build", "Brine2D.Build.targets");
            if (File.Exists(candidate))
                return candidate;
            dir = dir.Parent;
        }

        throw new FileNotFoundException("Brine2D.Build.targets not found above " + AppContext.BaseDirectory);
    }
}
