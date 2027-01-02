using Brine2D.Engine;
using Brine2D.Hosting;
using Microsoft.Extensions.DependencyInjection;

namespace Brine2D.Tests.Hosting;

public sealed class GameApplicationBuilderTests
{
    private static GameApplicationBuilder Headless()
        => GameApplication.CreateBuilder().Configure(o => o.Headless = true);

    [Fact]
    public async Task Build_CalledTwice_ThrowsWithDescriptiveMessage()
    {
        var builder = Headless();
        await using var _ = builder.Build();

        var ex = Assert.Throws<InvalidOperationException>(() => builder.Build());

        Assert.Contains("Build() has been called", ex.Message);
    }

    [Fact]
    public async Task Configure_AfterBuild_Throws()
    {
        var builder = Headless();
        await using var _ = builder.Build();

        Assert.Throws<InvalidOperationException>(() => builder.Configure(_ => { }));
    }

    [Fact]
    public async Task AddScene_AfterBuild_Throws()
    {
        var builder = Headless();
        await using var _ = builder.Build();

        Assert.Throws<InvalidOperationException>(() => builder.AddScene<EmptyScene>());
    }

    [Fact]
    public async Task ConfigureScene_AfterBuild_Throws()
    {
        var builder = Headless();
        await using var _ = builder.Build();

        Assert.Throws<InvalidOperationException>(() => builder.ConfigureScene(_ => { }));
    }

    [Fact]
    public async Task ConfigureBrine2D_AfterBuild_Throws()
    {
        var builder = Headless();
        await using var _ = builder.Build();

        Assert.Throws<InvalidOperationException>(() => builder.ConfigureBrine2D(_ => { }));
    }

    [Fact]
    public void AddScene_CalledTwice_RegistersTransientOnce()
    {
        var builder = Headless();

        builder.AddScene<EmptyScene>();
        builder.AddScene<EmptyScene>();

        var registrationCount = builder.Services
            .Count(d => d.ServiceType == typeof(EmptyScene));

        Assert.Equal(1, registrationCount);
    }

    [Fact]
    public void Build_SceneWithUnregisteredDependency_ThrowsWithSceneNameAndParameterType()
    {
        var builder = Headless();
        builder.AddScene<SceneWithUnregisteredDep>();

        var ex = Assert.Throws<GameConfigurationException>(() => builder.Build());

        Assert.Contains(nameof(SceneWithUnregisteredDep), ex.Message);
        Assert.Contains(nameof(IUnregisteredService),     ex.Message);
    }

    [Fact]
    public async Task Build_SceneWithRegisteredDependency_DoesNotThrow()
    {
        var builder = Headless();
        builder.Services.AddSingleton<IUnregisteredService, StubService>();
        builder.AddScene<SceneWithUnregisteredDep>();

        await using var game = builder.Build();
    }

    [Fact]
    public async Task Build_SceneWithOptionalDependency_DoesNotThrow()
    {
        var builder = Headless();
        builder.AddScene<SceneWithOptionalDep>();

        await using var _ = builder.Build();
    }

    [Fact]
    public void ConfigureBrine2D_ThrowingDelegate_ThrowsGameConfigurationException()
    {
        var builder = Headless();
        builder.ConfigureBrine2D(_ => throw new Exception("brine config failure"));

        var ex = Assert.Throws<GameConfigurationException>(() => builder.Build());

        Assert.Contains("ConfigureBrine2D", ex.Message);
    }

    [Fact]
    public void AddScenes_NonSceneType_Throws()
    {
        var builder = Headless();

        Assert.Throws<ArgumentException>(() =>
            builder.AddScenes(s => s.Add(typeof(string))));
    }

    [Fact]
    public void AddScenes_SceneByType_ValidatesDependencies()
    {
        var builder = Headless();
        builder.AddScenes(s => s.Add(typeof(SceneWithUnregisteredDep)));

        var ex = Assert.Throws<GameConfigurationException>(() => builder.Build());

        Assert.Contains(nameof(IUnregisteredService), ex.Message);
    }

    [Fact]
    public void AddRange_NonSceneType_Throws()
    {
        var builder = Headless();

#pragma warning disable CS0618 // Still supported until 3.0.
        Assert.Throws<ArgumentException>(() =>
            builder.AddScenes(s => s.AddRange(typeof(string))));
#pragma warning restore CS0618
    }

    private sealed class EmptyScene : Scene { }

    private interface IUnregisteredService { }
    private sealed class StubService : IUnregisteredService { }

    private sealed class SceneWithUnregisteredDep : Scene
    {
        // ReSharper disable once UnusedParameter.Local
        public SceneWithUnregisteredDep(IUnregisteredService dep) { }
    }

    private sealed class SceneWithOptionalDep : Scene
    {
        // ReSharper disable once UnusedParameter.Local
        public SceneWithOptionalDep(IUnregisteredService? dep = null) { }
    }
}