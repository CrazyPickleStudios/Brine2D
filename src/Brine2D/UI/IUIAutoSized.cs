using Brine2D.Rendering;

namespace Brine2D.UI;

/// <summary>
/// A component whose <see cref="IUIComponent.Size"/> comes from measuring its content at render time.
/// Containers call <see cref="RefreshAutoSize"/> before resolving an anchor so that centre, right and bottom
/// anchors use the current size rather than the one left by the previous frame.
/// </summary>
internal interface IUIAutoSized
{
    /// <summary>
    /// Re-measures the content and updates <see cref="IUIComponent.Size"/>. Does nothing when the size is
    /// fixed or there is nothing to measure.
    /// </summary>
    void RefreshAutoSize(IRenderer renderer);
}
