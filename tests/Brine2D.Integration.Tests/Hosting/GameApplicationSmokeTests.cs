using Brine2D.Core;
using Brine2D.Engine;
using Brine2D.Hosting;
using Brine2D.Input;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

// RunAsync is obsolete but still supported, so it stays covered here.
#pragma warning disable CS0618

namespace Brine2D.Integration.Tests.Hosting;

/// <summary>
/// Smoke tests for the full startup + hosting lifecycle in headless mode.
/// Verifies the Build → Run → Dispose path without requiring a window or hardware.
/// </summary>
public class GameApplicationSmokeTests
{
    private static GameApplicationBuilder HeadlessBuilder() =>
        GameApplication.CreateBuilder()
            .Configure(o => o.Headless = true);

    [Fact]
    public async Task Build_InHeadlessMode_SucceedsAndDisposesCleanly()
    {
        await using var game = HeadlessBuilder().Build();
    }

    [Fact]
    public async Task Build_InHeadlessMode_RegistersTheInputLayerManagerByDefault()
    {
        await using var game = HeadlessBuilder().Build();

        Assert.NotNull(game.Services.GetService<InputLayerManager>());
    }

    [Fact]
    public async Task Build_WithUseInputLayers_RegistersASingleInputLayerManager()
    {
        var builder = HeadlessBuilder().ConfigureBrine2D(b => b.UseInputLayers());
        await using var game = builder.Build();

        Assert.Equal(1, game.Services.GetServices<InputLayerManager>().Count());
        Assert.Same(
            game.Services.GetRequiredService<InputLayerManager>(),
            game.Services.GetRequiredService<InputLayerManager>());
    }

    [Fact]
    public async Task RunAsync_CancelledExternally_CompletesNormally()
    {
        await using var game = HeadlessBuilder().Build();

        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(2));

        await game.RunAsync<NeverExitScene>(cts.Token);
    }

    [Fact]
    public async Task RunAsync_SceneRequestsExit_CompletesWithoutHanging()
    {
        await using var game = HeadlessBuilder().Build();

        await game.RunAsync<ImmediateExitScene>(
            sp => new ImmediateExitScene(sp.GetRequiredService<IHostApplicationLifetime>()));
    }

    [Fact]
    public async Task RunAsync_CalledTwice_Throws()
    {
        var game = HeadlessBuilder().Build();

        var sceneEntered = new TaskCompletionSource();
        var firstRun = game.RunAsync<SignalingScene>(sp => new SignalingScene(sceneEntered));

        await sceneEntered.Task.WaitAsync(TimeSpan.FromSeconds(5));

        await Assert.ThrowsAsync<InvalidOperationException>(() => game.RunAsync<NeverExitScene>());

        await game.DisposeAsync();

        try { await firstRun; }
        catch (TaskCanceledException) { }
    }

    [Fact]
    public async Task RunAsync_AfterDispose_ThrowsObjectDisposedException()
    {
        var game = HeadlessBuilder().Build();

        await game.DisposeAsync();

        await Assert.ThrowsAsync<ObjectDisposedException>(() => game.RunAsync<NeverExitScene>());
    }

    [Fact]
    public async Task RunAsync_FatalSceneException_PropagatesAndDisposesCleanly()
    {
        await using var game = HeadlessBuilder().Build();

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => game.RunAsync<FaultyScene>());

        Assert.Contains("Intentional test failure", ex.Message);
    }

    [Fact]
    public async Task RunAsync_FaultyConfigureScene_ThrowsGameConfigurationException()
    {
        await using var game = HeadlessBuilder()
            .ConfigureScene(_ => throw new Exception("scene config failure"))
            .Build();

        var ex = await Assert.ThrowsAsync<GameConfigurationException>(() => game.RunAsync<NeverExitScene>());

        Assert.Contains("ConfigureScene", ex.Message);
    }

    [Fact]
    public async Task DisposeAsync_CalledTwice_DoesNotThrow()
    {
        var game = HeadlessBuilder().Build();

        await game.DisposeAsync();
        await game.DisposeAsync();
    }

    [Fact]
    public async Task DisposeAsync_WhileRunning_CancelsGameThreadAndCompletes()
    {
        var game = HeadlessBuilder().Build();

        var sceneEntered = new TaskCompletionSource();
        var runTask = game.RunAsync<SignalingScene>(sp => new SignalingScene(sceneEntered));

        await sceneEntered.Task.WaitAsync(TimeSpan.FromSeconds(5));

        await game.DisposeAsync();

        Assert.True(runTask.IsCompleted);
    }

    [Fact]
    public async Task Run_RunsOnCallingThread_AndRestoresSynchronizationContext()
    {
        await using var game = HeadlessBuilder().Build();

        var probe = new ThreadProbe();
        var context = new SynchronizationContext();
        var previous = SynchronizationContext.Current;
        int callingThread;
        SynchronizationContext? contextAfterRun;

        SynchronizationContext.SetSynchronizationContext(context);
        try
        {
            callingThread = Environment.CurrentManagedThreadId;
            game.Run<ProbeScene>(sp => new ProbeScene(probe, sp.GetRequiredService<IHostApplicationLifetime>()));
            contextAfterRun = SynchronizationContext.Current;
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previous);
        }

        Assert.Equal(callingThread, probe.ThreadId);
        Assert.Null(probe.Context);
        Assert.Same(context, contextAfterRun);
    }

    [Fact]
    public async Task Run_CancelledExternally_ReturnsNormally()
    {
        await using var game = HeadlessBuilder().Build();

        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(2));

        game.Run<NeverExitScene>(cts.Token);
    }

    [Fact]
    public async Task Run_FatalSceneException_ThrowsOnCaller()
    {
        await using var game = HeadlessBuilder().Build();

        var ex = Assert.Throws<InvalidOperationException>(() => game.Run<FaultyScene>());

        Assert.Contains("Intentional test failure", ex.Message);
    }

    [Fact]
    public async Task Run_WhileRunning_Throws()
    {
        var game = HeadlessBuilder().Build();

        var sceneEntered = new TaskCompletionSource();
        var firstRun = game.RunAsync<SignalingScene>(sp => new SignalingScene(sceneEntered));

        await sceneEntered.Task.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Throws<InvalidOperationException>(() => game.Run<NeverExitScene>());

        await game.DisposeAsync();

        try { await firstRun; }
        catch (TaskCanceledException) { }
    }

    [Fact]
    public async Task Run_AfterDispose_ThrowsObjectDisposedException()
    {
        var game = HeadlessBuilder().Build();

        await game.DisposeAsync();

        Assert.Throws<ObjectDisposedException>(() => game.Run<NeverExitScene>());
    }

    [Fact]
    public async Task DisposeAsync_FromAnotherThreadWhileRunIsBlocking_EndsRun()
    {
        var game = HeadlessBuilder().Build();

        var sceneEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var runTask = Task.Run(() => game.Run<SignalingScene>(sp => new SignalingScene(sceneEntered)));

        await sceneEntered.Task.WaitAsync(TimeSpan.FromSeconds(5));

        await game.DisposeAsync();

        await runTask.WaitAsync(TimeSpan.FromSeconds(5));
    }

    private sealed class ThreadProbe
    {
        public int ThreadId { get; set; }
        public SynchronizationContext? Context { get; set; }
    }

    private sealed class ProbeScene : Scene
    {
        private readonly ThreadProbe _probe;
        private readonly IHostApplicationLifetime _lifetime;

        public ProbeScene(ThreadProbe probe, IHostApplicationLifetime lifetime)
        {
            _probe = probe;
            _lifetime = lifetime;
        }

        protected internal override void OnEnter()
        {
            _probe.ThreadId = Environment.CurrentManagedThreadId;
            _probe.Context = SynchronizationContext.Current;
            _lifetime.StopApplication();
        }
    }

    private sealed class NeverExitScene : Scene { }

    private sealed class FaultyScene : Scene
    {
        protected internal override void OnUpdate(GameTime gameTime)
            => throw new InvalidOperationException("Intentional test failure");
    }

    private sealed class ImmediateExitScene : Scene
    {
        private readonly IHostApplicationLifetime _lifetime;
        public ImmediateExitScene(IHostApplicationLifetime lifetime) => _lifetime = lifetime;
        protected internal override void OnEnter() => _lifetime.StopApplication();
    }

    private sealed class SignalingScene : Scene
    {
        private readonly TaskCompletionSource _entered;
        public SignalingScene(TaskCompletionSource entered) => _entered = entered;
        protected internal override void OnEnter() => _entered.TrySetResult();
    }
}