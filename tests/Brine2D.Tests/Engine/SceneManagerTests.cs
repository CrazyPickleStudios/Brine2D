using System.Collections.Frozen;
using Brine2D.Audio;
using Brine2D.Core;
using Brine2D.ECS;
using Brine2D.Engine;
using Brine2D.Engine.Transitions;
using Brine2D.Hosting;
using Brine2D.Input;
using Brine2D.Rendering;
using Brine2D.Systems.Audio;
using Brine2D.Systems.Lifetime;
using Brine2D.Systems.Tween;
using Brine2D.Systems.Physics;
using Brine2D.Systems.Rendering;
using Brine2D.Threading;
using Brine2D.UI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using System.Numerics;

namespace Brine2D.Tests.Engine;

public class SceneManagerTests : TestBase
{
    [Fact]
    public async Task LoadInitialScene_SetsCurrentScene_AndCallsLifecycleInOrder()
    {
        await using var manager = CreateManager(CreateScopeFactory(typeof(TrackingScene)));

        await manager.LoadInitialSceneAsync<TrackingScene>(null, CancellationToken.None);

        var scene = Assert.IsType<TrackingScene>(manager.CurrentScene);
        Assert.True(scene.LoadCalled);
        Assert.True(scene.EnterCalled);
        Assert.True(scene.LoadCalledBeforeEnter);
    }

    [Fact]
    public async Task LoadScene_ExitsAndUnloadsOldScene_WhenTransitioning()
    {
        await using var manager = CreateManager(CreateScopeFactory(typeof(TrackingScene), typeof(SimpleScene)));

        await manager.LoadInitialSceneAsync<TrackingScene>(null, CancellationToken.None);
        var first = Assert.IsType<TrackingScene>(manager.CurrentScene);

        await manager.LoadInitialSceneAsync<SimpleScene>(null, CancellationToken.None);

        Assert.True(first.ExitCalled);
        Assert.True(first.UnloadCalled);
        Assert.IsType<SimpleScene>(manager.CurrentScene);
    }

    [Fact]
    public async Task LoadScene_CalledFromOnEnter_QueuesPendingTransition_ThatExecutesNextFrame()
    {
        await using var manager = CreateManager(CreateScopeFactory(typeof(SimpleScene)));
        var sceneLoop = (ISceneLoop)manager;

        await manager.LoadInitialSceneAsync<TransitionOnEnterScene>(
            _ => new TransitionOnEnterScene(manager),
            CancellationToken.None);

        // Simulate the next game loop frame — the pending transition queued from OnEnter should fire.
        sceneLoop.BeginFrame();
        sceneLoop.ProcessDeferredTransitions(CancellationToken.None);

        var pendingLoad = sceneLoop.ActiveLoadTask;
        Assert.NotNull(pendingLoad);
        await pendingLoad;

        Assert.IsType<SimpleScene>(manager.CurrentScene);
    }

    [Fact]
    public async Task SceneLoadFailed_FiresEvent_AndAutoLoadsFallback_WhenNoHandlerQueuesRecovery()
    {
        var fallback = new FallbackSceneConfiguration(typeof(SimpleScene));
        await using var manager = CreateManager(
            CreateScopeFactory(typeof(ThrowingScene), typeof(SimpleScene)),
            fallback: fallback);

        SceneLoadFailedEventArgs? capturedArgs = null;
        manager.SceneLoadFailed += (_, args) => capturedArgs = args;

        await Assert.ThrowsAnyAsync<Exception>(() =>
            manager.LoadInitialSceneAsync<ThrowingScene>(null, CancellationToken.None));

        var sceneLoop = (ISceneLoop)manager;
        sceneLoop.BeginFrame();
        sceneLoop.RaiseSceneLoadFailedIfPending();
        sceneLoop.ProcessDeferredTransitions(CancellationToken.None);

        var fallbackLoad = sceneLoop.ActiveLoadTask;
        Assert.NotNull(fallbackLoad);
        await fallbackLoad;

        Assert.NotNull(capturedArgs);
        Assert.IsType<SimpleScene>(manager.CurrentScene);
    }

    [Fact]
    public async Task SceneLoadFailed_RecoveryHandlerQueuesScene_FallbackIsNotLoaded()
    {
        var fallback = new FallbackSceneConfiguration(typeof(SimpleScene));
        await using var manager = CreateManager(
            CreateScopeFactory(typeof(ThrowingScene), typeof(RecoveryScene), typeof(SimpleScene)),
            fallback: fallback);

        manager.SceneLoadFailed += (_, _) => manager.LoadScene<RecoveryScene>();

        await Assert.ThrowsAnyAsync<Exception>(() =>
            manager.LoadInitialSceneAsync<ThrowingScene>(null, CancellationToken.None));

        var sceneLoop = (ISceneLoop)manager;
        sceneLoop.BeginFrame();
        sceneLoop.RaiseSceneLoadFailedIfPending();
        sceneLoop.ProcessDeferredTransitions(CancellationToken.None);

        var recoveryLoad = sceneLoop.ActiveLoadTask;
        Assert.NotNull(recoveryLoad);
        await recoveryLoad;

        Assert.IsType<RecoveryScene>(manager.CurrentScene);
    }

    [Fact]
    public async Task LoadInitialScene_AssignsSceneCamera_ToRendererCamera()
    {
        var renderer = Substitute.For<IRenderer>();
        var cameraManager = Substitute.For<ICameraManager>();
        await using var manager = CreateManager(
            CreateScopeFactory(typeof(SimpleScene)),
            renderer: renderer,
            cameraManager: cameraManager);

        await manager.LoadInitialSceneAsync<SimpleScene>(null, CancellationToken.None);

        cameraManager.Received(1).RegisterCamera(ICameraManager.MainCameraName, Arg.Any<ICamera>());
        renderer.Received(1).Camera = Arg.Any<ICamera>();
    }

    [Fact]
    public async Task Render_RunsSceneThenPostProcessingThenOverlayThenUIThenEndFrame()
    {
        var log = new List<string>();
        var renderer = Substitute.For<IRenderer>();
        renderer.When(r => r.BeginFrame()).Do(_ => log.Add("BeginFrame"));
        renderer.When(r => r.ApplyPostProcessing()).Do(_ => log.Add("ApplyPostProcessing"));
        renderer.When(r => r.EndFrame()).Do(_ => log.Add("EndFrame"));
        await using var manager = CreateManager(CreateScopeFactory(typeof(OverlayScene)), renderer: renderer);
        await manager.LoadInitialSceneAsync<OverlayScene>(_ => new OverlayScene(log, renderer), CancellationToken.None);

        manager.Render(default);

        Assert.Equal(
            new[] { "BeginFrame", "OnRender", "ApplyPostProcessing", "OnRenderOverlay", "OnRenderUI", "EndFrame" },
            log);
    }

    [Fact]
    public async Task Render_ClearsCameraDuringOverlay_ThenRestoresIt()
    {
        var log = new List<string>();
        var renderer = Substitute.For<IRenderer>();
        await using var manager = CreateManager(CreateScopeFactory(typeof(OverlayScene)), renderer: renderer);
        var scene = new OverlayScene(log, renderer);
        await manager.LoadInitialSceneAsync<OverlayScene>(_ => scene, CancellationToken.None);
        var sceneCamera = renderer.Camera;
        Assert.NotNull(sceneCamera);

        manager.Render(default);

        Assert.Same(sceneCamera, scene.CameraDuringRender);
        Assert.Null(scene.CameraDuringOverlay);
        Assert.Same(sceneCamera, renderer.Camera);
    }

    [Fact]
    public async Task Render_RestoresCamera_WhenOverlayThrows()
    {
        var renderer = Substitute.For<IRenderer>();
        await using var manager = CreateManager(CreateScopeFactory(typeof(OverlayScene)), renderer: renderer);
        var scene = new OverlayScene([], renderer) { ThrowInOverlay = true };
        await manager.LoadInitialSceneAsync<OverlayScene>(_ => scene, CancellationToken.None);
        var sceneCamera = renderer.Camera;

        Assert.Throws<InvalidOperationException>(() => manager.Render(default));

        Assert.Same(sceneCamera, renderer.Camera);
    }

    [Fact]
    public async Task Render_RunsOverlayThenBeginUIPhaseThenUIThenEndFrame()
    {
        var log = new List<string>();
        var renderer = Substitute.For<IRenderer>();
        renderer.When(r => r.BeginFrame()).Do(_ => log.Add("BeginFrame"));
        renderer.When(r => r.ApplyPostProcessing()).Do(_ => log.Add("ApplyPostProcessing"));
        renderer.When(r => r.BeginUIPhase()).Do(_ => log.Add("BeginUIPhase"));
        renderer.When(r => r.EndFrame()).Do(_ => log.Add("EndFrame"));
        await using var manager = CreateManager(CreateScopeFactory(typeof(OverlayScene)), renderer: renderer);
        await manager.LoadInitialSceneAsync<OverlayScene>(_ => new OverlayScene(log, renderer), CancellationToken.None);

        manager.Render(default);

        Assert.Equal(
            new[]
            {
                "BeginFrame", "OnRender", "ApplyPostProcessing", "OnRenderOverlay", "BeginUIPhase", "OnRenderUI", "EndFrame"
            },
            log);
    }

    [Fact]
    public async Task Render_ClearsCameraDuringUI_ThenRestoresIt()
    {
        var renderer = Substitute.For<IRenderer>();
        await using var manager = CreateManager(CreateScopeFactory(typeof(OverlayScene)), renderer: renderer);
        var scene = new OverlayScene([], renderer);
        await manager.LoadInitialSceneAsync<OverlayScene>(_ => scene, CancellationToken.None);
        var sceneCamera = renderer.Camera;
        Assert.NotNull(sceneCamera);

        manager.Render(default);

        Assert.Null(scene.CameraDuringUI);
        Assert.Same(sceneCamera, renderer.Camera);
    }

    [Fact]
    public async Task Render_RestoresCamera_WhenUIThrows()
    {
        var renderer = Substitute.For<IRenderer>();
        await using var manager = CreateManager(CreateScopeFactory(typeof(OverlayScene)), renderer: renderer);
        var scene = new OverlayScene([], renderer) { ThrowInUI = true };
        await manager.LoadInitialSceneAsync<OverlayScene>(_ => scene, CancellationToken.None);
        var sceneCamera = renderer.Camera;

        Assert.Throws<InvalidOperationException>(() => manager.Render(default));

        Assert.Same(sceneCamera, renderer.Camera);
    }

    [Fact]
    public async Task Render_SceneWithoutUI_StillBeginsUIPhaseBeforeEndFrame()
    {
        var log = new List<string>();
        var renderer = Substitute.For<IRenderer>();
        renderer.When(r => r.BeginUIPhase()).Do(_ => log.Add("BeginUIPhase"));
        renderer.When(r => r.EndFrame()).Do(_ => log.Add("EndFrame"));
        await using var manager = CreateManager(CreateScopeFactory(typeof(SimpleScene)), renderer: renderer);
        await manager.LoadInitialSceneAsync<SimpleScene>(null, CancellationToken.None);

        manager.Render(default);

        Assert.Equal(new[] { "BeginUIPhase", "EndFrame" }, log);
    }

    [Fact]
    public async Task Render_SceneWithoutOverlay_StillPostProcessesAndEndsFrame()
    {
        var log = new List<string>();
        var renderer = Substitute.For<IRenderer>();
        renderer.When(r => r.ApplyPostProcessing()).Do(_ => log.Add("ApplyPostProcessing"));
        renderer.When(r => r.EndFrame()).Do(_ => log.Add("EndFrame"));
        await using var manager = CreateManager(CreateScopeFactory(typeof(SimpleScene)), renderer: renderer);
        await manager.LoadInitialSceneAsync<SimpleScene>(null, CancellationToken.None);

        manager.Render(default);

        Assert.Equal(new[] { "ApplyPostProcessing", "EndFrame" }, log);
    }

    [Fact]
    public async Task CanvasWiring_UpdatesAndRendersSceneCanvas()
    {
        var input = CreateMouseInput(Vector2.Zero);
        var renderer = Substitute.For<IRenderer>();
        var component = Substitute.For<IUIComponent>();
        component.Visible.Returns(true);
        component.Enabled.Returns(true);
        await using var manager = CreateManager(CreateCanvasScopeFactory(false, input), renderer: renderer, input: input);
        await manager.LoadInitialSceneAsync<SimpleScene>(
            sp => { sp.GetRequiredService<UICanvas>().Add(component); return new SimpleScene(); },
            CancellationToken.None);

        manager.Update(new GameTime(TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(0.25), 1));
        manager.Render(default);

        component.Received().Update(0.25f);
        component.Received().Render(renderer);
    }

    [Fact]
    public async Task CanvasWiring_RendersCanvasInUIPhaseBeforeOnRenderUI()
    {
        var log = new List<string>();
        var input = CreateMouseInput(Vector2.Zero);
        var renderer = Substitute.For<IRenderer>();
        renderer.When(r => r.BeginUIPhase()).Do(_ => log.Add("BeginUIPhase"));
        var component = Substitute.For<IUIComponent>();
        component.Visible.Returns(true);
        component.When(c => c.Render(Arg.Any<IRenderer>())).Do(_ => log.Add("Canvas"));
        var scene = new OverlayScene(log, renderer);
        await using var manager = CreateManager(
            CreateScopeFactory(s => s.AddScoped(_ => new UICanvas(input)), typeof(OverlayScene)),
            renderer: renderer,
            input: input);
        await manager.LoadInitialSceneAsync<OverlayScene>(
            sp => { sp.GetRequiredService<UICanvas>().Add(component); return scene; },
            CancellationToken.None);

        manager.Render(default);

        Assert.Equal(new[] { "OnRender", "OnRenderOverlay", "BeginUIPhase", "Canvas", "OnRenderUI" }, log);
    }

    [Fact]
    public async Task CanvasWiring_WithoutLayerManager_FeedsMouseInputToCanvas()
    {
        var button = new UIButton("Go", new Vector2(10f, 10f), new Vector2(100f, 40f));
        int clicks = 0;
        button.OnClick += () => clicks++;
        var input = CreateMouseInput(new Vector2(50f, 30f));
        await using var manager = CreateManager(CreateCanvasScopeFactory(false, input), input: input);
        await manager.LoadInitialSceneAsync<SimpleScene>(
            sp => { sp.GetRequiredService<UICanvas>().Add(button); return new SimpleScene(); },
            CancellationToken.None);

        SetLeftButton(input, pressed: true, released: false);
        manager.Update(default);
        SetLeftButton(input, pressed: false, released: true);
        manager.Update(default);

        Assert.Equal(1, clicks);
    }

    [Fact]
    public async Task CanvasWiring_WithLayerManager_RegistersCanvasAsLayerInsteadOfDirectInput()
    {
        var button = new UIButton("Go", new Vector2(10f, 10f), new Vector2(100f, 40f));
        int clicks = 0;
        button.OnClick += () => clicks++;
        var input = CreateMouseInput(new Vector2(50f, 30f));
        var factory = CreateCanvasScopeFactory(true, input);
        await using var manager = CreateManager(factory, input: input);
        await manager.LoadInitialSceneAsync<SimpleScene>(
            sp => { sp.GetRequiredService<UICanvas>().Add(button); return new SimpleScene(); },
            CancellationToken.None);
        var layers = factory.CreateScope().ServiceProvider.GetRequiredService<InputLayerManager>();

        SetLeftButton(input, pressed: true, released: false);
        manager.Update(default);
        SetLeftButton(input, pressed: false, released: true);
        manager.Update(default);
        Assert.Equal(0, clicks);

        SetLeftButton(input, pressed: true, released: false);
        layers.ProcessInput();
        SetLeftButton(input, pressed: false, released: true);
        layers.ProcessInput();

        Assert.Equal(1, clicks);
    }

    [Fact]
    public async Task CanvasWiring_AfterSceneChange_UnregistersPreviousCanvasLayer()
    {
        var input = CreateMouseInput(Vector2.Zero);
        var factory = CreateCanvasScopeFactory(true, input);
        await using var manager = CreateManager(factory, input: input);
        var layers = factory.CreateScope().ServiceProvider.GetRequiredService<InputLayerManager>();
        UICanvas? first = null;
        await manager.LoadInitialSceneAsync<SimpleScene>(
            sp => { first = sp.GetRequiredService<UICanvas>(); return new SimpleScene(); },
            CancellationToken.None);
        UICanvas? second = null;

        await manager.LoadInitialSceneAsync<SimpleScene>(
            sp => { second = sp.GetRequiredService<UICanvas>(); return new SimpleScene(); },
            CancellationToken.None);

        Assert.NotSame(first, second);
        var probe = Substitute.For<IInputLayer>();
        probe.Priority.Returns(0);
        layers.RegisterLayer(probe);
        layers.ProcessInput();
        probe.Received(1).ProcessMouseInput(input, Arg.Any<bool>());
    }

    private static readonly Vector2 OverButton = new(50f, 30f);
    private static readonly Vector2 AwayFromButton = new(500f, 500f);

    private async Task<(SceneManager Manager, SimpleScene Scene, IInputContext Input, InputLayerManager? Layers)> LoadSceneWithButtonAsync(
        bool withLayerManager, bool autoWire = true)
    {
        var button = new UIButton("Go", new Vector2(10f, 10f), new Vector2(100f, 40f));
        var input = CreateMouseInput(AwayFromButton);
        var factory = CreateCanvasScopeFactory(withLayerManager, input);
#pragma warning disable CS0618
        var manager = CreateManager(
            factory,
            input: input,
            options: new Brine2DOptions { LoadingScreenMinimumDisplayMs = 0, AutoWireUICanvas = autoWire });
#pragma warning restore CS0618
        var scene = new SimpleScene();
        await manager.LoadInitialSceneAsync<SimpleScene>(
            sp => { sp.GetRequiredService<UICanvas>().Add(button); return scene; },
            CancellationToken.None);
        var layers = withLayerManager ? factory.CreateScope().ServiceProvider.GetRequiredService<InputLayerManager>() : null;
        return (manager, scene, input, layers);
    }

    [Fact]
    public async Task UIConsumedMouse_WithoutLayerManager_IsTrueOverUIAndFalseAwayFromIt()
    {
        var (manager, scene, input, _) = await LoadSceneWithButtonAsync(withLayerManager: false);
        await using var _ = manager;

        input.MousePosition.Returns(OverButton);
        manager.Update(default);
        var over = scene.UIConsumedMouse;

        input.MousePosition.Returns(AwayFromButton);
        manager.Update(default);

        Assert.True(over);
        Assert.False(scene.UIConsumedMouse);
    }

    [Fact]
    public async Task UIConsumedMouse_WithLayerManager_IsTrueOverUIAndFalseAwayFromIt()
    {
        var (manager, scene, input, layers) = await LoadSceneWithButtonAsync(withLayerManager: true);
        await using var _ = manager;

        input.MousePosition.Returns(OverButton);
        layers!.ProcessInput();
        var over = scene.UIConsumedMouse;

        input.MousePosition.Returns(AwayFromButton);
        layers.ProcessInput();

        Assert.True(over);
        Assert.False(scene.UIConsumedMouse);
    }

    [Fact]
    public async Task UIConsumedMouse_WithAnotherLayerConsumingInput_IsTrue()
    {
        var (manager, scene, _, layers) = await LoadSceneWithButtonAsync(withLayerManager: true);
        await using var _ = manager;
        var other = Substitute.For<IInputLayer>();
        other.Priority.Returns(5000);
        other.ProcessMouseInput(Arg.Any<IInputContext>(), Arg.Any<bool>()).Returns(true);
        layers!.RegisterLayer(other);

        layers.ProcessInput();

        Assert.True(scene.UIConsumedMouse);
    }

    [Fact]
    public async Task UIConsumed_BeforeAnyInputProcessed_IsFalse()
    {
        var (manager, scene, _, _) = await LoadSceneWithButtonAsync(withLayerManager: false);
        await using var _ = manager;

        Assert.False(scene.UIConsumedMouse);
        Assert.False(scene.UIConsumedKeyboard);
        Assert.False(scene.UIConsumedGamepad);
    }

    [Fact]
    public async Task UIConsumedKeyboard_WhileATextInputHasFocus_IsTrue()
    {
        var input = CreateMouseInput(new Vector2(50f, 20f));
        var textInput = new UITextInput(new Vector2(10f, 10f), new Vector2(100f, 30f));
        var scene = new SimpleScene();
        await using var manager = CreateManager(CreateCanvasScopeFactory(false, input), input: input);
        await manager.LoadInitialSceneAsync<SimpleScene>(
            sp => { sp.GetRequiredService<UICanvas>().Add(textInput); return scene; },
            CancellationToken.None);

        SetLeftButton(input, pressed: true, released: false);
        manager.Update(default);
        SetLeftButton(input, pressed: false, released: true);
        manager.Update(default);

        Assert.True(scene.UIConsumedKeyboard);
    }

    [Fact]
    public async Task UIConsumedMouse_WhenCanvasWiringDisabled_IsFalse()
    {
        var (manager, scene, input, _) = await LoadSceneWithButtonAsync(withLayerManager: false, autoWire: false);
        await using var _ = manager;

        input.MousePosition.Returns(OverButton);
        manager.Update(default);

        Assert.False(scene.UIConsumedMouse);
    }

    [Fact]
    public async Task UIConsumedMouse_AfterSceneChangeToSceneWithoutHover_IsFalse()
    {
        var (manager, _, input, _) = await LoadSceneWithButtonAsync(withLayerManager: false);
        await using var _ = manager;
        input.MousePosition.Returns(OverButton);
        manager.Update(default);
        var next = new SimpleScene();

        await manager.LoadInitialSceneAsync<SimpleScene>(sp => next, CancellationToken.None);
        manager.Update(default);

        Assert.False(next.UIConsumedMouse);
    }

#pragma warning disable CS0618
    [Fact]
    public async Task CanvasWiring_Disabled_DoesNotUpdateOrRenderCanvas()
    {
        var input = CreateMouseInput(Vector2.Zero);
        var renderer = Substitute.For<IRenderer>();
        var component = Substitute.For<IUIComponent>();
        component.Visible.Returns(true);
        component.Enabled.Returns(true);
        await using var manager = CreateManager(
            CreateCanvasScopeFactory(false, input),
            renderer: renderer,
            input: input,
            options: new Brine2DOptions { LoadingScreenMinimumDisplayMs = 0, AutoWireUICanvas = false });
        await manager.LoadInitialSceneAsync<SimpleScene>(
            sp => { sp.GetRequiredService<UICanvas>().Add(component); return new SimpleScene(); },
            CancellationToken.None);

        manager.Update(default);
        manager.Render(default);

        component.DidNotReceive().Update(Arg.Any<float>());
        component.DidNotReceive().Render(Arg.Any<IRenderer>());
    }
#pragma warning restore CS0618

    [Fact]
    public async Task LoadInitialSceneAsync_DefaultConfiguration_RegistersLifetimeSystem()
    {
        var world = Substitute.For<IEntityWorld>();
        await using var manager = CreateManager(
            CreateScopeFactory(services => services.AddScoped(_ => world), typeof(SimpleScene)),
            worldConfig: new SceneWorldConfiguration(null, FrozenSet<Type>.Empty));

        await manager.LoadInitialSceneAsync<SimpleScene>(null, CancellationToken.None);

        world.Received(1).AddSystem<LifetimeSystem>(Arg.Any<Action<LifetimeSystem>?>());
    }

    [Fact]
    public async Task LoadInitialSceneAsync_LifetimeSystemExcluded_DoesNotRegisterIt()
    {
        var world = Substitute.For<IEntityWorld>();
        await using var manager = CreateManager(
            CreateScopeFactory(services => services.AddScoped(_ => world), typeof(SimpleScene)),
            worldConfig: new SceneWorldConfiguration(null, new[] { typeof(LifetimeSystem) }.ToFrozenSet()));

        await manager.LoadInitialSceneAsync<SimpleScene>(null, CancellationToken.None);

        world.DidNotReceive().AddSystem<LifetimeSystem>(Arg.Any<Action<LifetimeSystem>?>());
    }

    [Fact]
    public async Task LoadInitialSceneAsync_DefaultConfiguration_RegistersPositionTweenSystem()
    {
        var world = Substitute.For<IEntityWorld>();
        await using var manager = CreateManager(
            CreateScopeFactory(services => services.AddScoped(_ => world), typeof(SimpleScene)),
            worldConfig: new SceneWorldConfiguration(null, FrozenSet<Type>.Empty));

        await manager.LoadInitialSceneAsync<SimpleScene>(null, CancellationToken.None);

        world.Received(1).AddSystem<PositionTweenSystem>(Arg.Any<Action<PositionTweenSystem>?>());
    }

    [Fact]
    public async Task LoadInitialSceneAsync_PositionTweenSystemExcluded_DoesNotRegisterIt()
    {
        var world = Substitute.For<IEntityWorld>();
        await using var manager = CreateManager(
            CreateScopeFactory(services => services.AddScoped(_ => world), typeof(SimpleScene)),
            worldConfig: new SceneWorldConfiguration(null, new[] { typeof(PositionTweenSystem) }.ToFrozenSet()));

        await manager.LoadInitialSceneAsync<SimpleScene>(null, CancellationToken.None);

        world.DidNotReceive().AddSystem<PositionTweenSystem>(Arg.Any<Action<PositionTweenSystem>?>());
    }

    [Fact]
    public async Task LoadScene_WithFadeTransition_KeepsOutgoingSceneUntilScreenIsCovered()
    {
        await using var manager = CreateManager(CreateScopeFactory(typeof(TrackingScene), typeof(SimpleScene)));
        await manager.LoadInitialSceneAsync<TrackingScene>(null, CancellationToken.None);
        var first = Assert.IsType<TrackingScene>(manager.CurrentScene);

        manager.LoadScene<SimpleScene>(new FadeTransition(1f));
        var load = ((ISceneLoop)manager).ActiveLoadTask!;
        await Task.Delay(50);

        Assert.False(load.IsCompleted);
        Assert.False(first.ExitCalled);
        Assert.False(first.UnloadCalled);
        Assert.Null(manager.CurrentScene);

        manager.Update(new GameTime(TimeSpan.Zero, TimeSpan.FromSeconds(0.6)));
        await load.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.True(first.ExitCalled);
        Assert.True(first.UnloadCalled);
        Assert.IsType<SimpleScene>(manager.CurrentScene);
    }

    [Fact]
    public async Task Render_WithFadeTransitionInFirstHalf_DrawsOutgoingScene()
    {
        await using var manager = CreateManager(CreateScopeFactory(typeof(TrackingScene), typeof(SimpleScene)));
        await manager.LoadInitialSceneAsync<TrackingScene>(null, CancellationToken.None);
        var first = Assert.IsType<TrackingScene>(manager.CurrentScene);
        manager.LoadScene<SimpleScene>(new FadeTransition(1f));
        var load = ((ISceneLoop)manager).ActiveLoadTask!;
        var frame = new GameTime(TimeSpan.Zero, TimeSpan.FromSeconds(0.1));

        manager.Update(frame);
        manager.Render(frame);

        Assert.Equal(1, first.RenderCount);

        manager.Update(new GameTime(TimeSpan.Zero, TimeSpan.FromSeconds(0.5)));
        await load.WaitAsync(TimeSpan.FromSeconds(5));
        manager.Render(frame);

        Assert.Equal(1, first.RenderCount);
    }

    [Fact]
    public async Task Update_WithFadeTransitionInFirstHalf_DoesNotUpdateOutgoingScene()
    {
        var world = Substitute.For<IEntityWorld>();
        await using var manager = CreateManager(
            CreateScopeFactory(services => services.AddScoped(_ => world), typeof(TrackingScene), typeof(SimpleScene)));
        await manager.LoadInitialSceneAsync<TrackingScene>(null, CancellationToken.None);
        manager.LoadScene<SimpleScene>(new FadeTransition(1f));

        manager.Update(new GameTime(TimeSpan.Zero, TimeSpan.FromSeconds(0.1)));

        world.DidNotReceive().Update(Arg.Any<GameTime>());
    }

    [Fact]
    public async Task LoadScene_TransitionWithoutOutgoingSceneSupport_DoesNotWait()
    {
        await using var manager = CreateManager(CreateScopeFactory(typeof(TrackingScene), typeof(SimpleScene)));
        await manager.LoadInitialSceneAsync<TrackingScene>(null, CancellationToken.None);
        var first = Assert.IsType<TrackingScene>(manager.CurrentScene);

        manager.LoadScene<SimpleScene>(new CutTransition());
        await ((ISceneLoop)manager).ActiveLoadTask!.WaitAsync(TimeSpan.FromSeconds(5));
        manager.Render(new GameTime(TimeSpan.Zero, TimeSpan.FromSeconds(0.1)));

        Assert.True(first.UnloadCalled);
        Assert.Equal(0, first.RenderCount);
        Assert.IsType<SimpleScene>(manager.CurrentScene);
    }

    [Fact]
    public async Task DisposeAsync_WhileWaitingForTransitionCover_TearsDownOutgoingScene()
    {
        var manager = CreateManager(CreateScopeFactory(typeof(TrackingScene), typeof(SimpleScene)));
        await manager.LoadInitialSceneAsync<TrackingScene>(null, CancellationToken.None);
        var first = Assert.IsType<TrackingScene>(manager.CurrentScene);
        manager.LoadScene<SimpleScene>(new FadeTransition(1f));
        var load = ((ISceneLoop)manager).ActiveLoadTask!;
        await Task.Delay(50);

        await manager.DisposeAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => load);
        Assert.True(first.UnloadCalled);
        Assert.Null(manager.CurrentScene);
    }

    [Fact]
    public async Task Render_DrawsTransitionAfterSceneUI()
    {
        var log = new List<string>();
        var renderer = Substitute.For<IRenderer>();
        renderer.When(r => r.BeginUIPhase()).Do(_ => log.Add("BeginUIPhase"));
        renderer.When(r => r.EndFrame()).Do(_ => log.Add("EndFrame"));
        var transition = new RecordingTransition(log) { ShowsOutgoingScene = true };
        await using var manager = CreateManager(CreateScopeFactory(typeof(OverlayScene), typeof(SimpleScene)), renderer: renderer);
        await manager.LoadInitialSceneAsync<OverlayScene>(_ => new OverlayScene(log, renderer), CancellationToken.None);
        manager.LoadScene<SimpleScene>(transition);
        await Task.Delay(50);
        log.Clear();

        manager.Render(default);

        Assert.Equal(
            new[] { "OnRender", "OnRenderOverlay", "BeginUIPhase", "OnRenderUI", "Transition", "EndFrame" },
            log);
    }

    [Fact]
    public async Task Render_DrawsTransitionAfterSceneCanvas()
    {
        var log = new List<string>();
        var input = CreateMouseInput(Vector2.Zero);
        var renderer = Substitute.For<IRenderer>();
        var component = Substitute.For<IUIComponent>();
        component.Visible.Returns(true);
        component.When(c => c.Render(Arg.Any<IRenderer>())).Do(_ => log.Add("Canvas"));
        var transition = new RecordingTransition(log) { ShowsOutgoingScene = true };
        await using var manager = CreateManager(
            CreateScopeFactory(s => s.AddScoped(_ => new UICanvas(input)), typeof(OverlayScene), typeof(SimpleScene)),
            renderer: renderer,
            input: input);
        await manager.LoadInitialSceneAsync<OverlayScene>(
            sp => { sp.GetRequiredService<UICanvas>().Add(component); return new OverlayScene(log, renderer); },
            CancellationToken.None);
        manager.LoadScene<SimpleScene>(transition);
        await Task.Delay(50);
        log.Clear();

        manager.Render(default);

        Assert.Equal(new[] { "OnRender", "OnRenderOverlay", "Canvas", "OnRenderUI", "Transition" }, log);
    }

    [Fact]
    public async Task Render_DrawsTransitionInUIPhase_WhenNoSceneIsActive()
    {
        var log = new List<string>();
        var renderer = Substitute.For<IRenderer>();
        renderer.When(r => r.BeginUIPhase()).Do(_ => log.Add("BeginUIPhase"));
        var transition = new RecordingTransition(log);
        var gate = new TaskCompletionSource();
        await using var manager = CreateManager(
            CreateScopeFactory(services => services.AddScoped(_ => new GatedScene(gate.Task)), typeof(SimpleScene)),
            renderer: renderer);
        await manager.LoadInitialSceneAsync<SimpleScene>(null, CancellationToken.None);
        manager.LoadScene<GatedScene>(transition);
        var load = ((ISceneLoop)manager).ActiveLoadTask!;
        await Task.Delay(50);
        log.Clear();

        manager.Render(default);

        Assert.Equal(new[] { "BeginUIPhase", "Transition" }, log);
        gate.SetResult();
        await load.WaitAsync(TimeSpan.FromSeconds(5));
    }

    private sealed class RecordingTransition(List<string> log) : ISceneTransition
    {
        public float Duration => 1f;
        public bool IsComplete => false;
        public float Progress => 0f;
        public bool ShowsOutgoingScene { get; init; }
        public void Begin() { }
        public void Update(GameTime gameTime) { }
        public void Render(IRenderer renderer) => log.Add("Transition");
    }

    private sealed class GatedScene(Task gate) : Scene
    {
        protected internal override Task OnLoadAsync(CancellationToken ct, IProgress<float>? progress = null) => gate;
    }

    private sealed class CutTransition : ISceneTransition
    {
        public float Duration => 1f;
        public bool IsComplete => false;
        public float Progress => 0f;
        public void Begin() { }
        public void Update(GameTime gameTime) { }
        public void Render(IRenderer renderer) { }
    }

    private SceneManager CreateManager(
        IServiceScopeFactory scopeFactory,
        IMainThreadDispatcher? dispatcher = null,
        FallbackSceneConfiguration? fallback = null,
        SceneWorldConfiguration? worldConfig = null,
        IRenderer? renderer = null,
        ICameraManager? cameraManager = null,
        IInputContext? input = null,
        Brine2DOptions? options = null) =>
        new(
            logger: NullLogger<SceneManager>.Instance,
            scopeFactory: scopeFactory,
            mainThreadDispatcher: dispatcher ?? CreateInlineDispatcher(),
            services: new SceneFrameworkServices(
            NullLoggerFactory.Instance,
            renderer ?? Substitute.For<IRenderer>(),
            input ?? Substitute.For<IInputContext>(),
            Substitute.For<IAudioPlayer>(),
            Substitute.For<IGameContext>()),
            cameraManager: cameraManager ?? Substitute.For<ICameraManager>(),
            options: options ?? new Brine2DOptions { LoadingScreenMinimumDisplayMs = 0 },
            sceneWorldConfig: worldConfig ?? ExcludeAllDefaultSystems(),
            fallbackSceneConfig: fallback);

    private static IMainThreadDispatcher CreateInlineDispatcher()
    {
        var dispatcher = Substitute.For<IMainThreadDispatcher>();
        dispatcher
            .RunOnMainThreadAsync(Arg.Any<Action>(), Arg.Any<CancellationToken>())
            .Returns(ci => { ci.Arg<Action>()(); return Task.CompletedTask; });
        return dispatcher;
    }

    private static IServiceScopeFactory CreateScopeFactory(params Type[] sceneTypes) =>
        CreateScopeFactory(null, sceneTypes);

    private static IServiceScopeFactory CreateScopeFactory(Action<IServiceCollection>? configure, params Type[] sceneTypes)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddScoped<IEntityWorld>(_ => Substitute.For<IEntityWorld>());
        services.AddScoped<ICamera>(_ => Substitute.For<ICamera>());
        foreach (var type in sceneTypes)
            services.AddTransient(type);
        configure?.Invoke(services);
        return services.BuildServiceProvider().GetRequiredService<IServiceScopeFactory>();
    }

    private static IInputContext CreateMouseInput(Vector2 position)
    {
        var input = Substitute.For<IInputContext>();
        input.MousePosition.Returns(position);
        return input;
    }

    private static void SetLeftButton(IInputContext input, bool pressed, bool released)
    {
        input.IsMouseButtonPressed(MouseButton.Left).Returns(pressed);
        input.IsMouseButtonReleased(MouseButton.Left).Returns(released);
        input.IsMouseButtonDown(MouseButton.Left).Returns(pressed);
    }

    private static IServiceScopeFactory CreateCanvasScopeFactory(bool withLayerManager, IInputContext input) =>
        CreateScopeFactory(
            services =>
            {
                services.AddScoped(_ => new UICanvas(input));
                if (withLayerManager)
                    services.AddSingleton(new InputLayerManager(input));
            },
            typeof(SimpleScene));

    private static SceneWorldConfiguration ExcludeAllDefaultSystems() => new(
        configure: null,
        excludedSystems: new[]
        {
            typeof(SpriteRenderingSystem),
            typeof(ParticleSystem),
            typeof(Box2DPhysicsSystem),
            typeof(AudioSystem),
            typeof(CameraSystem),
            typeof(DebugRenderer),
        }.ToFrozenSet());

    private sealed class SimpleScene : Scene { }

    private sealed class RecoveryScene : Scene { }

    private sealed class OverlayScene(List<string> log, IRenderer renderer) : Scene
    {
        public ICamera? CameraDuringRender { get; private set; }
        public ICamera? CameraDuringOverlay { get; private set; } = Substitute.For<ICamera>();
        public ICamera? CameraDuringUI { get; private set; } = Substitute.For<ICamera>();
        public bool ThrowInOverlay { get; init; }
        public bool ThrowInUI { get; init; }

        protected internal override void OnRender(GameTime gameTime)
        {
            log.Add("OnRender");
            CameraDuringRender = renderer.Camera;
        }

        protected internal override void OnRenderOverlay(GameTime gameTime)
        {
            log.Add("OnRenderOverlay");
            CameraDuringOverlay = renderer.Camera;
            if (ThrowInOverlay)
                throw new InvalidOperationException("overlay failure");
        }

        protected internal override void OnRenderUI(GameTime gameTime)
        {
            log.Add("OnRenderUI");
            CameraDuringUI = renderer.Camera;
            if (ThrowInUI)
                throw new InvalidOperationException("ui failure");
        }
    }

    private sealed class TrackingScene : Scene
    {
        public bool LoadCalled { get; private set; }
        public bool EnterCalled { get; private set; }
        public bool ExitCalled { get; private set; }
        public bool UnloadCalled { get; private set; }
        public bool LoadCalledBeforeEnter { get; private set; }
        public int RenderCount { get; private set; }

        protected internal override void OnRender(GameTime gameTime) => RenderCount++;

        protected internal override Task OnLoadAsync(CancellationToken ct, IProgress<float>? progress = null)
        {
            LoadCalled = true;
            LoadCalledBeforeEnter = !EnterCalled;
            return Task.CompletedTask;
        }

        protected internal override void OnEnter() => EnterCalled = true;
        protected internal override void OnExit() => ExitCalled = true;

        protected internal override Task OnUnloadAsync(CancellationToken ct)
        {
            UnloadCalled = true;
            return Task.CompletedTask;
        }
    }

    private sealed class ThrowingScene : Scene
    {
        protected internal override Task OnLoadAsync(CancellationToken ct, IProgress<float>? progress = null) =>
            Task.FromException(new InvalidOperationException("Deliberate test failure"));
    }

    private sealed class TransitionOnEnterScene(ISceneManager sceneManager) : Scene
    {
        protected internal override void OnEnter() => sceneManager.LoadScene<SimpleScene>();
    }
}