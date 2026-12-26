using System.Numerics;
using Brine2D.Core;
using Brine2D.Rendering.SDL.PostProcessing;

namespace Brine2D.Rendering;

internal sealed class Viewport : IViewport
{
    private readonly Lock _writeLock = new();
    private readonly LetterboxDesignResolution? _fixedResolution;
    private volatile State _state;

    public Viewport(LetterboxDesignResolution? fixedResolution = null, int initialWidth = 0, int initialHeight = 0)
    {
        _fixedResolution = fixedResolution;

        if (fixedResolution != null)
        {
            if (initialWidth <= 0 || initialHeight <= 0)
                (initialWidth, initialHeight) = (fixedResolution.Width, fixedResolution.Height);

            _state = CreateState(initialWidth, initialHeight, initialWidth, initialHeight,
                fixedResolution.ScaleMode, fixedResolution.ScaleFilter);
        }
        else
        {
            _state = CreateState(initialWidth, initialHeight, initialWidth, initialHeight,
                ViewportScaleMode.Fit, ViewportScaleFilter.Linear);
        }
    }

    public bool IsFixedResolution => _fixedResolution != null;

    public int DesignWidth => _fixedResolution?.Width ?? _state.WindowWidth;

    public int DesignHeight => _fixedResolution?.Height ?? _state.WindowHeight;

    public Vector2 DesignSize => new(DesignWidth, DesignHeight);

    public ViewportScaleMode ScaleMode
    {
        get => _state.ScaleMode;
        set
        {
            lock (_writeLock)
            {
                var state = _state;
                if (state.ScaleMode == value)
                    return;

                _state = CreateState(state.WindowWidth, state.WindowHeight, state.OutputWidth, state.OutputHeight,
                    value, state.ScaleFilter);
            }
        }
    }

    public ViewportScaleFilter ScaleFilter
    {
        get => _state.ScaleFilter;
        set
        {
            lock (_writeLock)
            {
                var state = _state;
                if (state.ScaleFilter == value)
                    return;

                _state = CreateState(state.WindowWidth, state.WindowHeight, state.OutputWidth, state.OutputHeight,
                    state.ScaleMode, value);
            }
        }
    }

    public ViewportLayout Layout => _state.Layout;

    public Vector2 WindowToDesign(Vector2 windowPosition)
    {
        if (_fixedResolution == null)
            return windowPosition;

        var state = _state;
        return state.Layout.OutputToDesign(WindowToOutput(state, windowPosition));
    }

    public Vector2 DesignToWindow(Vector2 designPosition)
    {
        if (_fixedResolution == null)
            return designPosition;

        var state = _state;
        return OutputToWindow(state, state.Layout.DesignToOutput(designPosition));
    }

    public Vector2 WindowToDesignDelta(Vector2 windowDelta)
    {
        if (_fixedResolution == null)
            return windowDelta;

        var state = _state;
        return state.Layout.OutputToDesignDelta(WindowToOutput(state, windowDelta));
    }

    public bool TryWindowToDesign(Vector2 windowPosition, out Vector2 designPosition)
    {
        if (_fixedResolution == null)
        {
            designPosition = windowPosition;
            return true;
        }

        var state = _state;
        var output = WindowToOutput(state, windowPosition);
        designPosition = state.Layout.OutputToDesign(output);
        return !state.Layout.IsValid || state.Layout.ContainsOutputPosition(output);
    }

    internal void Update(int windowWidth, int windowHeight, int outputWidth, int outputHeight)
    {
        lock (_writeLock)
        {
            var state = _state;
            if (state.WindowWidth == windowWidth && state.WindowHeight == windowHeight &&
                state.OutputWidth == outputWidth && state.OutputHeight == outputHeight)
            {
                return;
            }

            _state = CreateState(windowWidth, windowHeight, outputWidth, outputHeight,
                state.ScaleMode, state.ScaleFilter);
        }
    }

    private State CreateState(
        int windowWidth,
        int windowHeight,
        int outputWidth,
        int outputHeight,
        ViewportScaleMode scaleMode,
        ViewportScaleFilter scaleFilter)
    {
        var layout = _fixedResolution != null
            ? ViewportLayout.Compute(_fixedResolution.Width, _fixedResolution.Height, outputWidth, outputHeight, scaleMode)
            : CreateIdentityLayout(outputWidth, outputHeight, scaleMode);

        return new State(windowWidth, windowHeight, outputWidth, outputHeight, scaleMode, scaleFilter, layout);
    }

    private static ViewportLayout CreateIdentityLayout(int width, int height, ViewportScaleMode scaleMode)
    {
        width = Math.Max(width, 0);
        height = Math.Max(height, 0);
        var full = new Rectangle(0, 0, width, height);
        return new ViewportLayout(width, height, width, height, scaleMode, full, full);
    }

    private static Vector2 WindowToOutput(State state, Vector2 window)
    {
        if (state.WindowWidth <= 0 || state.WindowHeight <= 0 || state.OutputWidth <= 0 || state.OutputHeight <= 0)
            return window;

        return new Vector2(
            window.X * state.OutputWidth / state.WindowWidth,
            window.Y * state.OutputHeight / state.WindowHeight);
    }

    private static Vector2 OutputToWindow(State state, Vector2 output)
    {
        if (state.OutputWidth <= 0 || state.OutputHeight <= 0 || state.WindowWidth <= 0 || state.WindowHeight <= 0)
            return output;

        return new Vector2(
            output.X * state.WindowWidth / state.OutputWidth,
            output.Y * state.WindowHeight / state.OutputHeight);
    }

    private sealed record State(
        int WindowWidth,
        int WindowHeight,
        int OutputWidth,
        int OutputHeight,
        ViewportScaleMode ScaleMode,
        ViewportScaleFilter ScaleFilter,
        ViewportLayout Layout);
}
