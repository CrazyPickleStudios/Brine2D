using Brine2D.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Brine2D.Input;

public static class InputContextCollectionExtensions
{
    /// <summary>
    /// Makes sure the <see cref="InputLayerManager"/> is registered. It is already registered by default, so
    /// calling this is optional. The manager routes input to registered <see cref="IInputLayer"/>
    /// implementations in priority order, and layers can consume input to keep it from lower-priority layers.
    /// </summary>
    /// <remarks>
    /// The scene's <c>UICanvas</c> is registered as a layer automatically. To add your own layer, register it
    /// from your scene's <c>OnEnter()</c> via
    /// <c>Game.Services.GetRequiredService&lt;InputLayerManager&gt;().RegisterLayer(this)</c>. To check whether
    /// the UI took a click or key press, use the scene's <c>UIConsumedMouse</c>, <c>UIConsumedKeyboard</c> and
    /// <c>UIConsumedGamepad</c> properties.
    /// </remarks>
    public static Brine2DBuilder UseInputLayers(this Brine2DBuilder builder)
    {
        builder.Services.TryAddSingleton<InputLayerManager>();
        return builder;
    }
}