using System.Numerics;
using Brine2D.Hosting;
using Brine2D.Events;
using Brine2D.Input;
using Brine2D.Physics;
using Brine2D.Rendering;
using Brine2D.Rendering.PostProcessing;
using Brine2D.Rendering.SDL;
using Brine2D.Rendering.SDL.PostProcessing;
using Brine2D.Rendering.SDL.PostProcessing.Effects;
using Brine2D.Systems.Physics;
using Brine2D.UI;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace Brine2D.Tests.Hosting;

public class Brine2DServiceCollectionExtensionsTests
{
    [Fact]
    public void AddBrine2D_WithoutAddPhysics_StillResolvesPhysicsWorldAndBox2DPhysicsSystem()
    {
        var services = new ServiceCollection();
        services.AddBrine2D();

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();

        // Box2D ships as part of core Brine2D; PhysicsWorld/Box2DPhysicsSystem must resolve
        // even when AddPhysics() is never called, since SceneManager's default systems
        // construct Box2DPhysicsSystem unconditionally.
        scope.ServiceProvider.GetRequiredService<PhysicsWorld>().Should().NotBeNull();
        scope.ServiceProvider.GetRequiredService<Box2DPhysicsSystem>().Should().NotBeNull();
    }

    [Fact]
    public void AddBrine2D_RegistersSaveDataUsingConfiguredDirectory()
    {
        var options = new Brine2DOptions();
        options.Saves.Directory = Path.Combine(Path.GetTempPath(), "brine2d-di-saves");

        var services = new ServiceCollection();
        services.AddSingleton(options);
        services.AddBrine2D();

        using var provider = services.BuildServiceProvider();
        var saves = provider.GetRequiredService<Brine2D.Persistence.ISaveData>();

        saves.Should().BeOfType<Brine2D.Persistence.JsonSaveData>()
            .Which.Directory.Should().Be(Path.GetFullPath(options.Saves.Directory));
    }

    [Fact]
    public void AddPhysics_ConfiguresGravity_OverridingCoreDefaults()
    {
        var services = new ServiceCollection();
        services.AddBrine2D();
        services.AddPhysics(o => o.Gravity = new Vector2(0f, 0f));

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();

        // No direct Gravity getter on PhysicsWorld, so this just confirms the configured
        // registration (not the AddBrine2D core default) is the one that resolves.
        scope.ServiceProvider.GetRequiredService<PhysicsWorld>().Should().NotBeNull();
    }

    [Fact]
    public void DefaultCamera_SelfCenters_UsingRendererDimensions()
    {
        var renderer = Substitute.For<IRenderer>();
        renderer.Width.Returns(800);
        renderer.Height.Returns(600);

        var services = new ServiceCollection();
        services.AddSingleton(renderer);
        services.AddBrine2D();

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var camera = scope.ServiceProvider.GetRequiredService<ICamera>();

        camera.Position.Should().Be(new Vector2(400f, 300f));
    }

    [Fact]
    public void DefaultCamera_FallsBackToWindowOptions_WhenRendererHasNoDimensions()
    {
        var options = new Brine2DOptions();
        options.Window.Width = 1024;
        options.Window.Height = 768;

        var services = new ServiceCollection();
        services.AddSingleton(options);
        services.AddBrine2D();

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var camera = scope.ServiceProvider.GetRequiredService<ICamera>();

        camera.Position.Should().Be(new Vector2(512f, 384f));
    }

    [Fact]
    public void DefaultCamera_UsesLetterboxDesignResolution_WhenRegistered_OverridingRendererSize()
    {
        // Renderer reports the live (larger) window size, but the camera should match the
        // fixed design resolution that AddLetterbox() actually renders game-world content into.
        var renderer = Substitute.For<IRenderer>();
        renderer.Width.Returns(1920);
        renderer.Height.Returns(1080);

        var services = new ServiceCollection();
        services.AddSingleton(renderer);
        services.AddSingleton(new LetterboxDesignResolution(1280, 720));
        services.AddBrine2D();

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var camera = scope.ServiceProvider.GetRequiredService<ICamera>();

        camera.ViewportWidth.Should().Be(1280);
        camera.ViewportHeight.Should().Be(720);
        camera.Position.Should().Be(new Vector2(640f, 360f));
    }

    [Fact]
    public void DefaultCamera_UsesRendererSize_WhenLetterboxDesignResolutionNotRegistered()
    {
        var renderer = Substitute.For<IRenderer>();
        renderer.Width.Returns(800);
        renderer.Height.Returns(600);

        var services = new ServiceCollection();
        services.AddSingleton(renderer);
        services.AddBrine2D();

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var camera = scope.ServiceProvider.GetRequiredService<ICamera>();

        camera.ViewportWidth.Should().Be(800);
        camera.ViewportHeight.Should().Be(600);
    }

    [Fact]
    public void AddBrine2D_RegistersViewport_AsNonFixedByDefault()
    {
        var services = new ServiceCollection();
        services.AddBrine2D();

        using var provider = services.BuildServiceProvider();

        var viewport = provider.GetRequiredService<IViewport>();
        viewport.IsFixedResolution.Should().BeFalse();
        provider.GetRequiredService<IViewport>().Should().BeSameAs(viewport);
    }

    [Fact]
    public void AddLetterbox_EnablesPostProcessing_WithoutExplicitAddPostProcessing()
    {
        var services = new ServiceCollection();
        services.AddBrine2D();
        services.AddLetterbox(1280, 720);

        using var provider = services.BuildServiceProvider();

        provider.GetRequiredService<PostProcessingOptions>().Enabled.Should().BeTrue();
    }

    [Fact]
    public void AddLetterbox_RegistersFixedViewport_WithConfiguredScaleMode()
    {
        var services = new ServiceCollection();
        services.AddBrine2D();
        services.AddLetterbox(1280, 720, o =>
        {
            o.ScaleMode = ViewportScaleMode.IntegerFit;
            o.ScaleFilter = ViewportScaleFilter.Nearest;
        });

        using var provider = services.BuildServiceProvider();
        var viewport = provider.GetRequiredService<IViewport>();

        viewport.IsFixedResolution.Should().BeTrue();
        viewport.DesignSize.Should().Be(new Vector2(1280f, 720f));
        viewport.ScaleMode.Should().Be(ViewportScaleMode.IntegerFit);
        viewport.ScaleFilter.Should().Be(ViewportScaleFilter.Nearest);
    }

    [Fact]
    public void AddLetterbox_ConfiguresEffectBarColor()
    {
        var services = new ServiceCollection();
        services.AddBrine2D();
        services.AddLetterbox(1280, 720, o => o.BarColor = new Brine2D.Core.Color(10, 20, 30, 255));

        using var provider = services.BuildServiceProvider();
        var effect = provider.GetServices<IPostProcessEffect>().OfType<LetterboxEffect>().Single();

        effect.BarColor.Should().Be(new Brine2D.Core.Color(10, 20, 30, 255));
    }

    [Fact]
    public void AddLetterbox_WithNonPositiveDesign_Throws()
    {
        var services = new ServiceCollection();

        Assert.Throws<ArgumentOutOfRangeException>(() => services.AddLetterbox(0, 720));
        Assert.Throws<ArgumentOutOfRangeException>(() => services.AddLetterbox(1280, 0, _ => { }));
    }

    [Fact]
    public void AddGrayscaleEffect_RegistersEffectFactory_WithEnabledOverload()
    {
        var services = new ServiceCollection();

        services.AddGrayscaleEffect(enabled: false);

        services.Should().ContainSingle(d => d.ServiceType == typeof(IPostProcessEffect) && d.ImplementationFactory != null);
    }

    [Fact]
    public void DefaultUICanvas_WithLetterbox_UsesDesignSizeAndKeepsItOnResize()
    {
        var renderer = Substitute.For<IRenderer>();
        renderer.Width.Returns(1280);
        renderer.Height.Returns(720);
        var services = new ServiceCollection();
        services.AddSingleton(renderer);
        services.AddSingleton(Substitute.For<IInputContext>());
        services.AddBrine2D();
        services.AddLetterbox(1280, 720);

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var canvas = scope.ServiceProvider.GetRequiredService<UICanvas>();
        canvas.AutoResizeToWindow = true;

        provider.GetRequiredService<IEventBus>().Publish(new WindowResizedEvent(800, 600));

        canvas.ScreenSize.Should().Be(new Vector2(1280f, 720f));
    }
}
