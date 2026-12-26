using Brine2D.Engine;
using Brine2D.Hosting;
using Brine2D.Performance;
using Brine2D.Physics;
using Brine2D.Rendering;
using Brine2D.Rendering.SDL;
using Brine2D.Systems.Rendering;
using Brine2D.Tilemap;
using Brine2D.UI;
using FeatureDemos.Scenes;
using FeatureDemos.Scenes.Advanced;
using FeatureDemos.Scenes.Audio;
using FeatureDemos.Scenes.ECS;
using FeatureDemos.Scenes.Performance;
using FeatureDemos.Scenes.Rendering;
using FeatureDemos.Scenes.Transitions;
using FeatureDemos.Scenes.UI;

// Create the game application builder
var builder = GameApplication.CreateBuilder(args);

// Configure Brine2D options
builder.Configure(options =>
{
    options.Window.Title = "Brine2D - Feature Demos";
    options.Window.Width = 1280;
    options.Window.Height = 720;
    options.Rendering.VSync = true;
    options.Rendering.TargetFPS = 0;
    //options.Rendering.PreferredGPUDriver = GPUDriver.Vulkan;
    options.ECS.EnableMultiThreading = false;
});

// Optional features
builder.Services.AddLetterbox(1280, 720);
builder.Services.AddGrayscaleEffect(1280, 720, enabled: false); // toggled by the Letterbox demo to show scene-only post-processing
builder.Services.AddTextureAtlasing();
builder.Services.AddTilemapServices();
builder.Services.AddPhysics();
// UICanvas is registered by default via AddBrine2D() — no AddUICanvas() call needed.
builder.Services.AddPerformanceMonitoring();

// ConfigureScene is the right place for project-wide system config
builder.ConfigureScene(world =>
    world.GetSystem<DebugRenderer>()!.IsEnabled = true); // enable debug globally

// Build and run (SDL registered here automatically!)
await using var game = builder.Build();
await game.RunAsync<MainMenuScene>();