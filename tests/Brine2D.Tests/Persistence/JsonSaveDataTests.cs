using Brine2D.Persistence;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using NSubstitute;

namespace Brine2D.Tests.Persistence;

public sealed class JsonSaveDataTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "brine2d-saves-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_directory))
            Directory.Delete(_directory, recursive: true);
    }

    private JsonSaveData CreateSaves() => new(new SaveOptions { Directory = _directory });

    [Fact]
    public void SerializerOptionsChangedBeforeFirstSaveStillApply()
    {
        var json = new System.Text.Json.JsonSerializerOptions();
        var saves = new JsonSaveData(new SaveOptions { Directory = _directory, SerializerOptions = json });

        json.PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.SnakeCaseLower;
        saves.Save("k", new { HighScore = 5 });

        File.ReadAllText(Path.Combine(_directory, "k.json")).Should().Contain("high_score");
    }

    private sealed class Progress
    {
        public int Level { get; set; }
        public List<int> Scores { get; set; } = [];
    }

    [Fact]
    public void SaveThenLoad_RoundTripsValue()
    {
        var saves = CreateSaves();

        saves.Save("progress", new Progress { Level = 4, Scores = [10, 20] });

        saves.TryLoad<Progress>("progress", out var loaded).Should().BeTrue();
        loaded!.Level.Should().Be(4);
        loaded.Scores.Should().Equal(10, 20);
    }

    [Fact]
    public void Save_CreatesDirectoryAndOverwritesExistingValue()
    {
        var saves = CreateSaves();

        saves.Save("highscore", 100);
        saves.Save("highscore", 250);

        saves.Load("highscore", 0).Should().Be(250);
        Directory.GetFiles(_directory).Should().ContainSingle();
    }

    [Fact]
    public void Save_PersistsAcrossInstances()
    {
        CreateSaves().Save("settings", "hello");

        CreateSaves().Load("settings", "").Should().Be("hello");
    }

    [Fact]
    public void TryLoad_MissingKey_ReturnsFalse()
    {
        CreateSaves().TryLoad<int>("nothing", out _).Should().BeFalse();
    }

    [Fact]
    public void Load_MissingKey_ReturnsDefault()
    {
        CreateSaves().Load("nothing", 42).Should().Be(42);
    }

    [Fact]
    public void Load_CorruptFile_ReturnsDefaultInsteadOfThrowing()
    {
        var saves = CreateSaves();
        Directory.CreateDirectory(_directory);
        File.WriteAllText(Path.Combine(_directory, "broken.json"), "{ not json");

        saves.TryLoad<Progress>("broken", out _).Should().BeFalse();
        saves.Load("broken", 7).Should().Be(7);
    }

    [Fact]
    public void TryLoad_JsonNull_ReturnsFalse()
    {
        var saves = CreateSaves();
        Directory.CreateDirectory(_directory);
        File.WriteAllText(Path.Combine(_directory, "empty.json"), "null");

        saves.TryLoad<Progress>("empty", out _).Should().BeFalse();
    }

    [Fact]
    public void Exists_ReflectsSaveAndDelete()
    {
        var saves = CreateSaves();
        saves.Exists("k").Should().BeFalse();

        saves.Save("k", 1);
        saves.Exists("k").Should().BeTrue();

        saves.Delete("k").Should().BeTrue();
        saves.Exists("k").Should().BeFalse();
        saves.Delete("k").Should().BeFalse();
    }

    [Fact]
    public void Save_LeavesNoTemporaryFiles()
    {
        var saves = CreateSaves();

        saves.Save("a", 1);
        saves.Save("a", 2);

        Directory.GetFiles(_directory).Select(Path.GetFileName).Should().Equal("a.json");
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("..")]
    [InlineData("../escape")]
    [InlineData("sub/key")]
    [InlineData("sub\\key")]
    [InlineData("bad:name")]
    [InlineData("trailing.")]
    [InlineData("trailing ")]
    [InlineData("what?")]
    [InlineData("a|b")]
    [InlineData("a*b")]
    [InlineData("a<b")]
    [InlineData("a>b")]
    [InlineData("a\"b")]
    [InlineData("tab\tkey")]
    [InlineData("CON")]
    [InlineData("nul")]
    [InlineData("com1")]
    [InlineData("LPT9")]
    [InlineData("aux.backup")]
    public void InvalidKeys_Throw(string key)
    {
        var saves = CreateSaves();

        saves.Invoking(s => s.Save(key, 1)).Should().Throw<ArgumentException>();
        saves.Invoking(s => s.Exists(key)).Should().Throw<ArgumentException>();
        saves.Invoking(s => s.TryLoad<int>(key, out _)).Should().Throw<ArgumentException>();
        saves.Invoking(s => s.Delete(key)).Should().Throw<ArgumentException>();
    }

    [Theory]
    [InlineData("highscores")]
    [InlineData("console")]
    [InlineData("com10")]
    [InlineData("lpt0")]
    [InlineData("auxiliary")]
    [InlineData("slot 1")]
    [InlineData("save-1_final.v2")]
    public void ValidKeys_AreAccepted(string key)
    {
        var saves = CreateSaves();

        saves.Invoking(s => s.Save(key, 1)).Should().NotThrow();
        saves.Load(key, 0).Should().Be(1);
    }

    [Fact]
    public void Save_IncludesPublicFieldsByDefault()
    {
        var saves = CreateSaves();

        saves.Save("vec", new System.Numerics.Vector2(3, 4));

        saves.Load("vec", System.Numerics.Vector2.Zero).Should().Be(new System.Numerics.Vector2(3, 4));
    }

    [Fact]
    public void Options_ResolveDirectory_UsesExplicitDirectory()
    {
        new SaveOptions { Directory = _directory }.ResolveDirectory().Should().Be(Path.GetFullPath(_directory));
    }

    [Fact]
    public void Options_ResolveDirectory_UsesApplicationNameInAppData()
    {
        var resolved = new SaveOptions { ApplicationName = "MyGame" }.ResolveDirectory();

        resolved.Should().Be(Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MyGame"));
    }

    [Fact]
    public void Options_ResolveDirectory_WithNothingConfigured_IsNotEmpty()
    {
        new SaveOptions().ResolveDirectory().Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public void TrySave_ValidKey_SavesAndReturnsTrue()
    {
        var saves = CreateSaves();

        saves.TrySave("highscore", 99).Should().BeTrue();

        saves.Load("highscore", 0).Should().Be(99);
    }

    [Fact]
    public void TrySave_WhenFolderCannotBeCreated_ReturnsFalseWhereSaveThrows()
    {
        var blocker = _directory + "-blocker";
        File.WriteAllText(blocker, "this file stands where the save folder should be");

        try
        {
            var saves = new JsonSaveData(new SaveOptions { Directory = blocker });

            saves.Invoking(s => s.Save("k", 1)).Should().Throw<IOException>();
            saves.TrySave("k", 1).Should().BeFalse();
        }
        finally
        {
            File.Delete(blocker);
        }
    }

    [Fact]
    public void TrySave_WhenFolderCannotBeCreated_LogsAWarning()
    {
        var blocker = _directory + "-blocker";
        File.WriteAllText(blocker, "blocked");
        var logger = Substitute.For<ILogger<JsonSaveData>>();

        try
        {
            new JsonSaveData(new SaveOptions { Directory = blocker }, logger).TrySave("k", 1);
        }
        finally
        {
            File.Delete(blocker);
        }

        logger.ReceivedCalls()
            .Should().Contain(c => c.GetMethodInfo().Name == "Log" && (LogLevel)c.GetArguments()[0]! == LogLevel.Warning);
    }

    [Fact]
    public void TrySave_InvalidKey_StillThrows()
    {
        CreateSaves().Invoking(s => s.TrySave("../escape", 1)).Should().Throw<ArgumentException>();
    }

    [Fact]
    public void ISaveData_TrySave_DefaultImplementation_ReturnsFalseOnDiskErrors()
    {
        ISaveData ioFailure = new FailingSaveData(new IOException("disk full"));
        ISaveData accessFailure = new FailingSaveData(new UnauthorizedAccessException());

        ioFailure.TrySave("k", 1).Should().BeFalse();
        accessFailure.TrySave("k", 1).Should().BeFalse();
    }

    [Fact]
    public void ISaveData_TrySave_DefaultImplementation_DoesNotSwallowOtherExceptions()
    {
        ISaveData badKey = new FailingSaveData(new ArgumentException("bad key"));

        badKey.Invoking(s => s.TrySave("k", 1)).Should().Throw<ArgumentException>();
    }

    [Fact]
    public void ISaveData_TrySave_DefaultImplementation_ReturnsTrueWhenSaveSucceeds()
    {
        ISaveData working = new FailingSaveData(null);

        working.TrySave("k", 1).Should().BeTrue();
    }

    private sealed class FailingSaveData(Exception? failure) : ISaveData
    {
        public bool Exists(string key) => false;

        public void Save<T>(string key, T value)
        {
            if (failure != null)
                throw failure;
        }

        public bool TryLoad<T>(string key, out T? value)
        {
            value = default;
            return false;
        }

        public T Load<T>(string key, T defaultValue) => defaultValue;

        public bool Delete(string key) => false;
    }
}
