using Brine2D.Core;
using Brine2D.Engine;
using Brine2D.Hosting;
using Brine2D.Input;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Brine2D.Integration.Tests.Hosting;

/// <summary>
/// Smoke tests for the full startup + hosting lifecycle in headless mode.
/// Verifies the Build → Run → Dispose path without requiring SDL3, a window, or hardware.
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