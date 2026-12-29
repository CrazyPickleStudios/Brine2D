using Brine2D.Assets;
using Brine2D.Common;
using Brine2D.Core;
using Brine2D.Events;
using Brine2D.Rendering.SDL.PostProcessing;
using Microsoft.Extensions.Logging;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Numerics;

namespace Brine2D.Rendering;

/// <summary>
/// SDL3 GPU API implementation of the renderer.
/// </summary>
[ExcludeFromCodeCoverage(Justification = "Requires a live SDL3 GPU context; covered by manual/hardware testing.")]
internal sealed partial class SDL3Renderer : IRenderer, ISDL3WindowProvider, ITextureContext
{
    private readonly ILogger<SDL3Renderer> _logger;
    private readonly ILoggerFactory _loggerFactory;
    private readonly RenderingOptions _renderingOptions;
    private readonly WindowOptions _windowOptions;
    private readonly AssetOptions? _assetOptions;
    private readonly IEventBus? _eventBus;

    private readonly SDL3RenderTargetManager _renderTargetManager;
    private readonly SDL3StateManager _stateManager;
    private readonly SDL3TextRenderer _textRenderer;
    private readonly SDL3BatchRenderer _batchRenderer;
    private readonly SDL3FrameManager _frameManager;
    private readonly SDL3PostProcessPipeline? _postProcessPipeline;
    private SDL3ParticleRenderer _particleRenderer;

    private nint _window;
    private nint _device;
    private GpuDeviceHandle? _gpuDeviceHandle;
    private SDL3.SDL.GPUTextureFormat _swapchainFormat;
    private nint _sampler;
    private nint _samplerNearest;
    private nint _whiteTexture;
    private nint _vertexBuffer;

    private readonly SDL3.SDL.GPUColorTargetInfo[] _colorTargetInfoBuf = new SDL3.SDL.GPUColorTargetInfo[1];
    private readonly SDL3.SDL.GPUTextureSamplerBinding[] _textureSamplerBindingBuf = new SDL3.SDL.GPUTextureSamplerBinding[1];
    private readonly SDL3.SDL.GPUBufferBinding[] _vertexBufferBindingBuf = new SDL3.SDL.GPUBufferBinding[1];
    private readonly SDL3.SDL.GPUBufferBinding[] _particleVertexBufferBindingBuf = new SDL3.SDL.GPUBufferBinding[2];

    private readonly List<DrawCallRecord> _pendingDrawCalls = new(64);
    private readonly HashSet<nint> _clearedSystemTargetsThisFrame = new(4);
    private readonly HashSet<RenderTarget> _clearedUserTargetsThisFrame = new(4);
    private readonly List<PendingTextureUpload> _pendingUploads = new();

    private IShaderLoader? _shaderLoader;
    private IShader? _vertexShader;
    private IShader? _fragmentShader;

    private Color _clearColor = new Color(52, 78, 65, 255);

    private bool _pixelSnapping;

    private readonly nint[] _blendModePipelines = new nint[Enum.GetValues<BlendMode>().Length];
    private readonly nint[] _postProcessBlendModePipelines = new nint[Enum.GetValues<BlendMode>().Length];
    private SDL3.SDL.GPUTextureFormat _postProcessFormat;
    private bool _hasDistinctPostProcessFormat;
    private readonly Action _flushBatchAction;

    private int _disposed;
    private bool _isRenderSuspended;
    private bool _postProcessingAppliedThisFrame;
    private RenderTarget? _overlayTarget;
    private bool _nativeUIActive;
    private Matrix4x4 _uiMatrix = Matrix4x4.Identity;
    private UITransform _uiTransform = UITransform.Identity;
    private float _textRasterScale = 1f;
    private readonly RasterScaleSettler _rasterScaleSettler = new();
    private bool _postProcessingFallbackWarningLogged;
    private bool _postProcessingResizePending;
    private bool _viewportResizePending;
    private bool _windowClaimed;
    private bool _zeroHandleWarningLoggedThisFrame;

    private int _viewportWidth;
    private int _viewportHeight;
    private readonly Viewport? _viewport;
    private int _pendingViewportWidth;
    private int _pendingViewportHeight;

    private readonly record struct DrawCallRecord(
        int FirstVertex,
        int VertexCount,
        nint TextureHandle,
        TextureScaleMode ScaleMode,
        nint RenderTargetHandle,
        int TargetWidth,
        int TargetHeight,
        nint Pipeline,
        SDL3.SDL.Rect Scissor,
        bool IsUserRenderTarget,
        RenderTarget? UserRenderTarget,
        ITexture? TextureRef,
        bool IsParticle,
        int ParticleFirstInstance,
        int ParticleInstanceCount,
        Matrix4x4 ViewProjection
    )
    {
        public nint ResolvedRenderTargetHandle => IsUserRenderTarget && UserRenderTarget != null
            ? UserRenderTarget.TextureHandle
            : RenderTargetHandle;

        public nint ResolvedTextureHandle => TextureRef switch
        {
            SDL3Texture t => t.Handle,
            RenderTargetTextureView v => v.Handle,
            _ => TextureHandle
        };
    }

    private readonly record struct PendingTextureUpload(nint Fence, nint TransferBuffer, SDL3Texture Texture);

    public Color ClearColor
    {
        get => _clearColor;
        set => _clearColor = value;
    }

    public bool PixelSnapping
    {
        get => _pixelSnapping;
        set
        {
            _pixelSnapping = value;
            _batchRenderer.PixelSnapping = value;
        }
    }

    public nint Window => _window;
    public nint Device => _device;
    internal GpuDeviceHandle? GpuDevice => _gpuDeviceHandle;
    internal SDL3.SDL.GPUTextureFormat SwapchainFormat => _swapchainFormat;
    public bool IsInitialized { get; private set; }

    /// <summary>
    /// Provides direct access to the hardware-instanced particle renderer.
    /// Used internally by <c>ParticleSystem</c> to submit instanced draw calls
    /// without going through the public <see cref="IRenderer"/> interface.
    /// </summary>
    internal SDL3ParticleRenderer ParticleRenderer => _particleRenderer;

    public ICamera? Camera
    {
        get => _stateManager.Camera;
        set
        {
            if (ReferenceEquals(_stateManager.Camera, value))
                return;

            // Vertices already appended to the open batch were generated under the
            // outgoing camera. Flush now so they get stamped with that camera's matrix
            // at FlushBatch time, instead of silently inheriting whatever camera is
            // active when the batch eventually flushes (see DrawCallRecord.ViewProjection).
            FlushBatch();
            _stateManager.Camera = value;
        }
    }

    public int Width => UsesDesignResolution ? _viewport!.DesignWidth : _viewportWidth;
    public int Height => UsesDesignResolution ? _viewport!.DesignHeight : _viewportHeight;

    private bool UsesDesignResolution =>
        ReportsDesignResolution(
            _viewport is { IsFixedResolution: true },
            _renderTargetManager.UsePostProcessing,
            _frameManager.HasActiveFrame,
            _postProcessingAppliedThisFrame,
            _overlayTarget != null,
            _nativeUIActive);

    // Between frames the applied flag is stale, so nothing is drawing at window resolution and scenes loading then must see the design size.
    internal static bool ReportsDesignResolution(
        bool isFixedResolution,
        bool usePostProcessing,
        bool hasActiveFrame,
        bool postProcessingApplied,
        bool overlayActive,
        bool nativeUIActive) =>
        isFixedResolution &&
        usePostProcessing &&
        (!hasActiveFrame || !postProcessingApplied || overlayActive || nativeUIActive);

    /// <summary>
    /// The post-processing target that draws currently land in, or <see langword="null"/> when they
    /// go to the swapchain: the main target before <see cref="ApplyPostProcessing"/>, and the
    /// intermediate overlay target after it when a presenter will scale the frame to the window.
    /// </summary>
    private RenderTarget? ActivePostProcessTarget
    {
        get
        {
            if (!_renderTargetManager.UsePostProcessing || _renderTargetManager.MainRenderTarget == null)
                return null;

            return _postProcessingAppliedThisFrame ? _overlayTarget : _renderTargetManager.MainRenderTarget;
        }
    }

    public SDL3Renderer(
        ILogger<SDL3Renderer> logger,
        ILoggerFactory loggerFactory,
        RenderingOptions renderingOptions,
        WindowOptions windowOptions,
        PostProcessingOptions? postProcessingOptions = null,
        SDL3PostProcessPipeline? postProcessPipeline = null,
        IFontLoader? fontLoader = null,
        IEventBus? eventBus = null,
        Brine2D.Rendering.SDL.PostProcessing.LetterboxDesignResolution? letterboxDesignResolution = null,
        Viewport? viewport = null,
        AssetOptions? assetOptions = null)
    {
        _viewport = viewport;
        _assetOptions = assetOptions;
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _loggerFactory = loggerFactory ?? throw new ArgumentNullException(nameof(loggerFactory));
        _renderingOptions = renderingOptions ?? throw new ArgumentNullException(nameof(renderingOptions));
        _windowOptions = windowOptions ?? throw new ArgumentNullException(nameof(windowOptions));

        _eventBus = eventBus;
        if (_eventBus == null)
            _logger.LogWarning("No event bus provided; window resize/hide/show events will not be handled");

        _viewportWidth = _windowOptions.Width;
        _viewportHeight = _windowOptions.Height;

        _stateManager = new SDL3StateManager(_loggerFactory.CreateLogger<SDL3StateManager>());

        _textRenderer = new SDL3TextRenderer(
            _loggerFactory.CreateLogger<SDL3TextRenderer>(),
            _loggerFactory,
            fontLoader,
            renderingOptions,
            assetOptions);

        _batchRenderer = new SDL3BatchRenderer(
            _loggerFactory.CreateLogger<SDL3BatchRenderer>(),
            renderingOptions);

        _pixelSnapping = renderingOptions.PixelSnapping;

        _particleRenderer = new SDL3ParticleRenderer(
            _loggerFactory.CreateLogger<SDL3ParticleRenderer>(),
            renderingOptions);

        _renderTargetManager = new SDL3RenderTargetManager(
            _loggerFactory.CreateLogger<SDL3RenderTargetManager>(),
            _loggerFactory,
            postProcessingOptions,
            postProcessPipeline,
            letterboxDesignResolution);

        _postProcessPipeline = postProcessPipeline;
        _frameManager = new SDL3FrameManager(_loggerFactory.CreateLogger<SDL3FrameManager>());
        _flushBatchAction = FlushBatch;
    }

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        if (IsInitialized)
        {
            _logger.LogWarning("GPU renderer already initialized");
            return;
        }

        _logger.LogInformation("Initializing SDL3 GPU renderer on thread {ThreadId}",
            Thread.CurrentThread.ManagedThreadId);

        try
        {
            var windowFlags = SDL3.SDL.WindowFlags.Vulkan;
            if (_windowOptions.Resizable)
                windowFlags |= SDL3.SDL.WindowFlags.Resizable;
            if (_windowOptions.Fullscreen)
                windowFlags |= SDL3.SDL.WindowFlags.Fullscreen;

            _window = SDL3.SDL.CreateWindow(
                _windowOptions.Title,
                _windowOptions.Width,
                _windowOptions.Height,
                windowFlags
            );

            if (_window == nint.Zero)
            {
                var error = SDL3.SDL.GetError();
                _logger.LogError("Failed to create window: {Error}", error);
                throw new InvalidOperationException($"Failed to create window: {error}");
            }

            var shaderFormats = SDL3.SDL.GPUShaderFormat.SPIRV |
                                SDL3.SDL.GPUShaderFormat.MSL |
                                SDL3.SDL.GPUShaderFormat.DXIL;

#if DEBUG
            const bool gpuDebugMode = true;
#else
            const bool gpuDebugMode = false;
#endif
            _device = SDL3.SDL.CreateGPUDevice(shaderFormats, gpuDebugMode, _renderingOptions.PreferredGPUDriver.ToSDL3DriverName());

            if (_device == nint.Zero)
            {
                var error = SDL3.SDL.GetError();
                _logger.LogError("Failed to create GPU device: {Error}", error);
                throw new InvalidOperationException($"Failed to create GPU device: {error}");
            }

            _gpuDeviceHandle = new GpuDeviceHandle(_device);

            if (!SDL3.SDL.ClaimWindowForGPUDevice(_device, _window))
            {
                var error = SDL3.SDL.GetError();
                _logger.LogError("Failed to claim window for GPU: {Error}", error);
                throw new InvalidOperationException($"Failed to claim window: {error}");
            }

            _windowClaimed = true;

            _swapchainFormat = SDL3.SDL.GetGPUSwapchainTextureFormat(_device, _window);

            var driverName = SDL3.SDL.GetGPUDeviceDriver(_device);
            _logger.LogInformation("GPU renderer initialized with driver: {Driver}, swapchain format: {Format}",
                driverName, _swapchainFormat);

            if (_renderingOptions.MsaaSamples > 1)
                _logger.LogWarning("MsaaSamples = {Samples} is set but MSAA is not yet implemented; running at 1x (no MSAA)",
                    _renderingOptions.MsaaSamples);

            _shaderLoader = new SDL3ShaderLoader(
                _loggerFactory.CreateLogger<SDL3ShaderLoader>(),
                _loggerFactory,
                _device,
                _assetOptions);

            _logger.LogInformation("Loading default shaders");
            (_vertexShader, _fragmentShader) = _shaderLoader.CreateDefaultShaders();
            _logger.LogDebug("Default shaders loaded");

            CreateSamplers();
            CreateWhiteTexture();
            CreateGraphicsPipeline();
            CreateVertexBuffer();
            _batchRenderer.Initialize(_device, _vertexBuffer, _whiteTexture);
            _renderTargetManager.Initialize(_gpuDeviceHandle!, _swapchainFormat);
            _frameManager.Initialize(_device, _window, _renderingOptions.VSync);
            CreatePostProcessPipelines();

            _logger.LogInformation("Loading particle shaders");
            LoadParticleShaders();
            CreateParticlePipelines();
            CreateParticlePostProcessPipelines();
            _particleRenderer.Initialize(_device);
            _logger.LogDebug("Particle renderer initialized");

            _textRenderer.AttachDevice(_device);
            await _textRenderer.LoadDefaultFontAsync(cancellationToken);

            if (_renderTargetManager.UsePostProcessing)
            {
                _renderTargetManager.CreatePostProcessingTargets(_viewportWidth, _viewportHeight);
                _renderTargetManager.SetSwapchainDimensions(_viewportWidth, _viewportHeight);
                _logger.LogInformation("Post-processing enabled");
            }

            _eventBus?.Subscribe<WindowResizedEvent>(OnWindowResized);
            _eventBus?.Subscribe<WindowHiddenEvent>(OnWindowHidden);
            _eventBus?.Subscribe<WindowShownEvent>(OnWindowShown);

            _viewport?.Update(_viewportWidth, _viewportHeight, _viewportWidth, _viewportHeight);
            if (_viewport is { IsFixedResolution: true } && !_renderTargetManager.UsePostProcessing)
            {
                _logger.LogWarning(
                    "A fixed design resolution is configured but post-processing is disabled; " +
                    "letterboxing and design-space input mapping will not be applied");
            }
            IsInitialized = true;
            _logger.LogInformation("SDL3 GPU renderer fully initialized");
        }
        catch
        {
            _logger.LogError("Initialization failed, releasing partially created GPU resources");
            Dispose();
            throw;
        }
    }

    /// <summary>
    /// Begins a new frame. Silently returns (no-op) when the renderer is not initialized,
    /// suspended, or unable to acquire GPU resources. Draw calls issued without a successful
    /// <see cref="BeginFrame"/> are dropped.
    /// </summary>
    public void BeginFrame()
    {
        if (Volatile.Read(ref _disposed) == 1 || !IsInitialized)
            return;

        PollPendingUploads();
        _textRenderer.BeginFrame();

        if (_isRenderSuspended)
            return;

        if (_viewportResizePending)
        {
            _viewportWidth = _pendingViewportWidth;
            _viewportHeight = _pendingViewportHeight;
            _viewportResizePending = false;
        }

        if (_postProcessingResizePending)
        {
            _renderTargetManager.CreatePostProcessingTargets(_viewportWidth, _viewportHeight);
            _renderTargetManager.SetSwapchainDimensions(_viewportWidth, _viewportHeight);
            _postProcessingResizePending = false;
        }

        _batchRenderer.Clear();
        _pendingDrawCalls.Clear();
        _clearedSystemTargetsThisFrame.Clear();
        _clearedUserTargetsThisFrame.Clear();
        _postProcessingAppliedThisFrame = false;
        _overlayTarget = null;
        LeaveUIPhase();
        _zeroHandleWarningLoggedThisFrame = false;

        _stateManager.ResetFrameState();
        _renderTargetManager.ResetFrameState();

        if (!_frameManager.BeginFrame())
            return;

        SyncViewport();

        _batchRenderer.NewFrame(_frameManager.CurrentFrameSlot);
        _particleRenderer.NewFrame(_frameManager.CurrentFrameSlot);
    }

    /// <summary>
    /// Applies scene post-processing effects to everything drawn so far this frame, ending the
    /// scene phase and starting the overlay phase.
    /// Only works if post-processing is enabled via options.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <see cref="SceneManager"/> calls this automatically between <c>OnRender</c> and
    /// <c>OnRenderOverlay</c>. Call it yourself only when driving the frame manually.
    /// </para>
    /// <para>
    /// Draws issued after this call are not post-processed. With a fixed design resolution
    /// (<c>AddLetterbox</c>) they are drawn onto the post-processed design-resolution image, in
    /// design coordinates, and the finished frame is scaled to the window in <see cref="EndFrame"/>.
    /// Without a fixed design resolution they go straight to the swapchain, where window pixels
    /// and design coordinates are the same thing.
    /// </para>
    /// </remarks>
    public void ApplyPostProcessing()
    {
        ThrowIfNotInitialized();

        if (!_frameManager.HasActiveFrame || _postProcessingAppliedThisFrame)
        {
            return;
        }

        FlushBatch();
        ExecuteDrawCalls();

        var mainRT = _renderTargetManager.MainRenderTarget;
        if (mainRT != null &&
            _renderTargetManager.UsePostProcessing &&
            !_clearedSystemTargetsThisFrame.Contains(mainRT.TextureHandle))
        {
            FullScreenQuad.Clear(_frameManager.CommandBuffer, mainRT.TextureHandle, mainRT.Width, mainRT.Height, _clearColor);
            _clearedSystemTargetsThisFrame.Add(mainRT.TextureHandle);
        }

        var result = _renderTargetManager.ApplyPostProcessing(
            this,
            _frameManager.SwapchainTexture,
            _frameManager.CommandBuffer,
            (int)_frameManager.SwapchainWidth,
            (int)_frameManager.SwapchainHeight);

        if (result.IntermediateOutput != null)
        {
            _overlayTarget = result.IntermediateOutput;
            _clearedSystemTargetsThisFrame.Add(_overlayTarget.TextureHandle);
        }
        else
        {
            if (!result.EffectsApplied && mainRT != null)
            {
                _frameManager.BlitToSwapchain(
                    mainRT.TextureHandle,
                    mainRT.Width,
                    mainRT.Height);
            }

            _clearedSystemTargetsThisFrame.Add(_frameManager.SwapchainTexture);
        }

        _postProcessingAppliedThisFrame = true;
        _postProcessingFallbackWarningLogged = false;
    }

    /// <summary>
    /// Ends the current frame and submits the command buffer.
    /// Silently returns (no-op) when the renderer is not initialized or disposed.
    /// When suspended, pending draw calls are discarded but the command buffer
    /// is still submitted so GPU resources are not leaked.
    /// </summary>
    public void EndFrame()
    {
        if (Volatile.Read(ref _disposed) == 1 || !IsInitialized)
            return;

        if (!_isRenderSuspended)
        {
            if (_batchRenderer.VertexCount > 0 || _pendingDrawCalls.Count > 0)
            {
                FlushBatch();
                ExecuteDrawCalls();
            }

            if (_renderTargetManager.UsePostProcessing &&
                !_postProcessingAppliedThisFrame &&
                _frameManager.HasActiveFrame &&
                _renderTargetManager.MainRenderTarget != null)
            {
                if (!_postProcessingFallbackWarningLogged)
                {
                    _logger.LogWarning("Post-processing is enabled but ApplyPostProcessing() was not called this frame; applying it now");
                    _postProcessingFallbackWarningLogged = true;
                }

                if (_clearedSystemTargetsThisFrame.Contains(_renderTargetManager.MainRenderTarget.TextureHandle))
                    ApplyPostProcessing();
            }

            PresentOverlayTarget();

            if (_frameManager.HasActiveFrame &&
                !_clearedSystemTargetsThisFrame.Contains(_frameManager.SwapchainTexture))
            {
                EnsureSwapchainCleared();
            }

            Debug.Assert(_renderTargetManager.RenderTargetStackDepth == 0,
                $"Render target stack has {_renderTargetManager.RenderTargetStackDepth} unpopped entries at EndFrame");
            Debug.Assert(_stateManager.ScissorRectStackDepth == 0,
                $"Scissor rect stack has {_stateManager.ScissorRectStackDepth} unpopped entries at EndFrame");

            _renderTargetManager.ResetFrameState();
            _stateManager.ResetFrameState();
            LeaveUIPhase();
        }

        _frameManager.EndFrame();
    }

    /// <summary>
    /// Starts the UI phase: finishes the scaled frame onto the window, then draws at native window
    /// resolution with coordinates still in design units. Does nothing without a fixed design resolution.
    /// </summary>
    public void BeginUIPhase()
    {
        ThrowIfNotInitialized();

        if (!_frameManager.HasActiveFrame || _nativeUIActive || _viewport is not { IsFixedResolution: true })
            return;

        if (_renderTargetManager.UsePostProcessing && !_postProcessingAppliedThisFrame)
            ApplyPostProcessing();

        if (_overlayTarget == null)
            return;

        FlushBatch();
        ExecuteDrawCalls();
        PresentOverlayTarget();

        var transform = UITransform.From(_viewport.Layout);

        _uiTransform = transform;
        _uiMatrix = transform.Matrix;
        _textRasterScale = _rasterScaleSettler.Update(transform.Scale);
        _nativeUIActive = true;
        _batchRenderer.SetSnapGrid(transform.Scale, transform.Offset);
    }

    private void LeaveUIPhase()
    {
        if (!_nativeUIActive && _textRasterScale == 1f)
            return;

        _nativeUIActive = false;
        _uiMatrix = Matrix4x4.Identity;
        _uiTransform = UITransform.Identity;
        _textRasterScale = 1f;
        _batchRenderer.ResetSnapGrid();
    }

    private void PresentOverlayTarget()
    {
        if (_overlayTarget == null || !_frameManager.HasActiveFrame)
            return;

        _renderTargetManager.Present(
            this,
            _overlayTarget,
            _frameManager.SwapchainTexture,
            _frameManager.CommandBuffer,
            (int)_frameManager.SwapchainWidth,
            (int)_frameManager.SwapchainHeight);
        _clearedSystemTargetsThisFrame.Add(_frameManager.SwapchainTexture);
        _overlayTarget = null;
    }

    private unsafe void EnsureSwapchainCleared()
    {
        var clearColor = new SDL3.SDL.FColor
        {
            R = _clearColor.R / 255f,
            G = _clearColor.G / 255f,
            B = _clearColor.B / 255f,
            A = _clearColor.A / 255f
        };

        _colorTargetInfoBuf[0] = new SDL3.SDL.GPUColorTargetInfo
        {
            Texture = _frameManager.SwapchainTexture,
            ClearColor = clearColor,
            LoadOp = SDL3.SDL.GPULoadOp.Clear,
            StoreOp = SDL3.SDL.GPUStoreOp.Store
        };

        nint renderPass;
        fixed (SDL3.SDL.GPUColorTargetInfo* colorTargetPtr = _colorTargetInfoBuf)
        {
            renderPass = SDL3.SDL.BeginGPURenderPass(
                _frameManager.CommandBuffer,
                (nint)colorTargetPtr,
                1,
                nint.Zero);
        }

        if (renderPass != nint.Zero)
            SDL3.SDL.EndGPURenderPass(renderPass);
    }

    public IRenderTarget CreateRenderTarget(int width, int height)
    {
        ThrowIfNotInitialized();
        return _renderTargetManager.CreateRenderTarget(width, height);
    }

    public void SetRenderTarget(IRenderTarget? target)
    {
        ThrowIfNotInitialized();

        FlushBatch();
        ExecuteDrawCalls();

        _renderTargetManager.SetRenderTarget(target);
    }

    public IRenderTarget? GetRenderTarget()
    {
        ThrowIfNotInitialized();
        return _renderTargetManager.CurrentRenderTarget;
    }

    /// <summary>
    /// Push the current render target onto a stack and set a new one.
    /// Useful for nested render-to-texture operations.
    /// </summary>
    public void PushRenderTarget(IRenderTarget? target)
    {
        ThrowIfNotInitialized();
        FlushBatch();
        ExecuteDrawCalls();
        _renderTargetManager.PushRenderTarget(target);
    }

    /// <summary>
    /// Pop the current render target from the stack.
    /// </summary>
    public void PopRenderTarget()
    {
        ThrowIfNotInitialized();
        FlushBatch();
        ExecuteDrawCalls();
        _renderTargetManager.PopRenderTarget();
    }

    public void SetScissorRect(Rectangle? rect)
    {
        ThrowIfNotInitialized();

        FlushBatch();

        var (w, h) = GetActiveViewportDimensions();
        _stateManager.SetScissorRect(rect, w, h);
    }

    public Rectangle? GetScissorRect()
    {
        ThrowIfNotInitialized();
        return _stateManager.CurrentScissorRect;
    }

    public void PushScissorRect(Rectangle? rect)
    {
        ThrowIfNotInitialized();
        FlushBatch();
        var (w, h) = GetActiveViewportDimensions();
        _stateManager.PushScissorRect(rect, w, h);
    }

    public void PopScissorRect()
    {
        ThrowIfNotInitialized();
        FlushBatch();
        var (w, h) = GetActiveViewportDimensions();
        _stateManager.PopScissorRect(w, h);
    }

    private void FlushBatch()
    {
        if (_batchRenderer.VertexCount == 0) return;
        if (!_frameManager.HasActiveFrame) return;

        if (_batchRenderer.FrameVertexOffset + _batchRenderer.VertexCount > _batchRenderer.MaxVertices)
        {
            _logger.LogDebug("VBO transfer buffer full, cycling mid-frame");
            ExecuteDrawCalls();
            _batchRenderer.ResetFrameVertexOffset();
        }

        var (renderTarget, targetWidth, targetHeight, isUserRenderTarget, userRenderTarget) = ResolveRenderTargetInfo();
        if (renderTarget == nint.Zero)
        {
            _logger.LogWarning("FlushBatch discarding {Count} vertices: render target handle is zero",
                _batchRenderer.VertexCount);
            _batchRenderer.Clear();
            return;
        }

        var (firstVertex, vertexCount) = _batchRenderer.StageForUpload();
        if (vertexCount == 0)
        {
            _batchRenderer.Clear();
            return;
        }

        var scissor = ComputeScissor(targetWidth, targetHeight);

        bool isPostProcessTarget = _hasDistinctPostProcessFormat &&
            !isUserRenderTarget &&
            ActivePostProcessTarget != null;

        nint pipeline = isPostProcessTarget
            ? _postProcessBlendModePipelines[(int)_stateManager.CurrentBlendMode]
            : _blendModePipelines[(int)_stateManager.CurrentBlendMode];

        _pendingDrawCalls.Add(new DrawCallRecord(
            firstVertex,
            vertexCount,
            _batchRenderer.CurrentBoundTexture,
            _batchRenderer.CurrentTextureScaleMode,
            renderTarget,
            targetWidth,
            targetHeight,
            pipeline,
            scissor,
            isUserRenderTarget,
            userRenderTarget,
            _batchRenderer.CurrentBoundTextureRef,
            false,
            0,
            0,
            ComputeViewProjection(targetWidth, targetHeight)
        ));

        _batchRenderer.Clear();
    }

    /// <summary>
    /// Records a hardware-instanced particle draw call into the pending draw call list.
    /// Called by <c>ParticleSystem</c> after staging instances via
    /// <see cref="SDL3ParticleRenderer.AppendInstances"/>.
    /// </summary>
    /// <param name="firstInstance">First instance index returned by <see cref="SDL3ParticleRenderer.AppendInstances"/>.</param>
    /// <param name="instanceCount">Number of instances to draw.</param>
    /// <param name="blendMode">Blend mode — selects the correct particle pipeline.</param>
    /// <param name="textureHandle">Raw GPU texture handle. Pass <see cref="nint.Zero"/> for SDF circle draws.</param>
    /// <param name="scaleMode">Texture scale mode used for sampler selection.</param>
    /// <param name="textureRef">Optional managed texture reference for handle resolution.</param>
    internal void EnqueueParticleDrawCall(
        int firstInstance,
        int instanceCount,
        BlendMode blendMode,
        nint textureHandle,
        TextureScaleMode scaleMode,
        ITexture? textureRef)
    {
        if (!_frameManager.HasActiveFrame) return;
        if (instanceCount <= 0) return;

        var (renderTarget, targetWidth, targetHeight, isUserRenderTarget, userRenderTarget) = ResolveRenderTargetInfo();
        if (renderTarget == nint.Zero) return;

        var scissor = ComputeScissor(targetWidth, targetHeight);

        bool isPostProcessTarget = _hasDistinctPostProcessFormat &&
            !isUserRenderTarget &&
            ActivePostProcessTarget != null;

        nint pipeline = isPostProcessTarget
            ? _particlePostProcessBlendModePipelines[(int)blendMode]
            : _particleBlendModePipelines[(int)blendMode];

        _pendingDrawCalls.Add(new DrawCallRecord(
            FirstVertex: 0,
            VertexCount: 0,
            TextureHandle: textureHandle,
            ScaleMode: scaleMode,
            RenderTargetHandle: renderTarget,
            TargetWidth: targetWidth,
            TargetHeight: targetHeight,
            Pipeline: pipeline,
            Scissor: scissor,
            IsUserRenderTarget: isUserRenderTarget,
            UserRenderTarget: userRenderTarget,
            TextureRef: textureRef,
            IsParticle: true,
            ParticleFirstInstance: firstInstance,
            ParticleInstanceCount: instanceCount,
            ViewProjection: ComputeViewProjection(targetWidth, targetHeight)
        ));
    }

    private (nint Handle, int Width, int Height, bool IsUserRenderTarget, RenderTarget? UserRenderTarget) ResolveRenderTargetInfo()
    {
        if (_renderTargetManager.CurrentRenderTarget != null)
        {
            var rt = _renderTargetManager.CurrentRenderTarget;
            if (rt is not RenderTarget concreteRt)
                throw new InvalidOperationException(
                    $"Unsupported render target type: {rt.GetType().Name} does not expose a GPU texture handle");
            return (concreteRt.TextureHandle, rt.Width, rt.Height, true, concreteRt);
        }
        var postProcessTarget = ActivePostProcessTarget;
        if (postProcessTarget != null)
        {
            return (postProcessTarget.TextureHandle, postProcessTarget.Width, postProcessTarget.Height, false, null);
        }
        return (_frameManager.SwapchainTexture,
                (int)_frameManager.SwapchainWidth,
                (int)_frameManager.SwapchainHeight,
                false,
                null);
    }

    private unsafe void ExecuteDrawCalls()
    {
        if (_pendingDrawCalls.Count == 0) return;

        if (!_frameManager.HasActiveFrame)
        {
            _pendingDrawCalls.Clear();
            return;
        }

        var commandBuffer = _frameManager.CommandBuffer;

        var copyPass = SDL3.SDL.BeginGPUCopyPass(commandBuffer);
        if (copyPass == nint.Zero)
        {
            _logger.LogError("Failed to begin copy pass for vertex upload: {Error}", SDL3.SDL.GetError());
            _pendingDrawCalls.Clear();
            return;
        }

        foreach (var dc in _pendingDrawCalls)
        {
            if (!dc.IsParticle)
                _batchRenderer.UploadWithinCopyPass(copyPass, dc.FirstVertex, dc.VertexCount);
        }

        if (_particleRenderer.StagedCount > 0)
            _particleRenderer.FlushToGPU(copyPass);

        SDL3.SDL.EndGPUCopyPass(copyPass);

        nint activeRenderPass = nint.Zero;
        nint activeRenderTarget = nint.Zero;
        nint failedRenderTarget = nint.Zero;
        nint activePipeline = nint.Zero;
        nint activeTexture = nint.Zero;
        TextureScaleMode activeScaleMode = default;
        SDL3.SDL.Rect activeScissor = default;
        bool scissorBound = false;
        bool samplerBound = false;
        bool activeIsParticleMode = false;
        Matrix4x4 activeViewProjection = default;

        foreach (var dc in _pendingDrawCalls)
        {
            var renderTargetHandle = dc.ResolvedRenderTargetHandle;

            if (renderTargetHandle == nint.Zero)
            {
                if (!_zeroHandleWarningLoggedThisFrame)
                {
                    _logger.LogWarning("Skipping draw call for a disposed or invalid render target");
                    _zeroHandleWarningLoggedThisFrame = true;
                }
                continue;
            }

            if (renderTargetHandle != activeRenderTarget)
            {
                if (activeRenderPass != nint.Zero)
                {
                    SDL3.SDL.EndGPURenderPass(activeRenderPass);
                    activeRenderPass = nint.Zero;
                }

                bool isFirstOnTarget = dc.IsUserRenderTarget && dc.UserRenderTarget != null
                    ? _clearedUserTargetsThisFrame.Add(dc.UserRenderTarget)
                    : _clearedSystemTargetsThisFrame.Add(renderTargetHandle);

                SDL3.SDL.FColor clearColor;
                if (dc.IsUserRenderTarget)
                {
                    clearColor = new SDL3.SDL.FColor { R = 0, G = 0, B = 0, A = 0 };
                }
                else
                {
                    clearColor = new SDL3.SDL.FColor
                    {
                        R = _clearColor.R / 255f,
                        G = _clearColor.G / 255f,
                        B = _clearColor.B / 255f,
                        A = _clearColor.A / 255f
                    };
                }

                _colorTargetInfoBuf[0] = new SDL3.SDL.GPUColorTargetInfo
                {
                    Texture = renderTargetHandle,
                    ClearColor = clearColor,
                    LoadOp = isFirstOnTarget ? SDL3.SDL.GPULoadOp.Clear : SDL3.SDL.GPULoadOp.Load,
                    StoreOp = SDL3.SDL.GPUStoreOp.Store
                };

                fixed (SDL3.SDL.GPUColorTargetInfo* colorTargetPtr = _colorTargetInfoBuf)
                {
                    activeRenderPass = SDL3.SDL.BeginGPURenderPass(
                        commandBuffer,
                        (nint)colorTargetPtr,
                        1,
                        nint.Zero);
                }

                activeRenderTarget = renderTargetHandle;

                if (activeRenderPass == nint.Zero)
                {
                    _logger.LogError("Failed to begin render pass: {Error}", SDL3.SDL.GetError());
                    failedRenderTarget = renderTargetHandle;
                    continue;
                }

                failedRenderTarget = nint.Zero;
                activePipeline = nint.Zero;
                activeTexture = nint.Zero;
                samplerBound = false;
                scissorBound = false;
                activeIsParticleMode = false;

                // Start in batch mode — slot 0 = batch vertex buffer.
                _vertexBufferBindingBuf[0] = new SDL3.SDL.GPUBufferBinding { Buffer = _vertexBuffer, Offset = 0 };
                SDL3.SDL.BindGPUVertexBuffers(activeRenderPass, 0, _vertexBufferBindingBuf, 1);

                var indexBinding = new SDL3.SDL.GPUBufferBinding { Buffer = _batchRenderer.IndexBuffer, Offset = 0 };
                SDL3.SDL.BindGPUIndexBuffer(activeRenderPass, ref indexBinding, SDL3.SDL.GPUIndexElementSize.IndexElementSize32Bit);

                var viewport = new SDL3.SDL.GPUViewport
                {
                    X = 0,
                    Y = 0,
                    W = dc.TargetWidth,
                    H = dc.TargetHeight,
                    MinDepth = 0.0f,
                    MaxDepth = 1.0f
                };
                SDL3.SDL.SetGPUViewport(activeRenderPass, ref viewport);
                PushUniformData(commandBuffer, dc.ViewProjection);
                activeViewProjection = dc.ViewProjection;
            }
            else if (dc.ViewProjection != activeViewProjection)
            {
                PushUniformData(commandBuffer, dc.ViewProjection);
                activeViewProjection = dc.ViewProjection;
            }

            if (failedRenderTarget == renderTargetHandle)
                continue;

            // Rebind vertex buffers when switching between batch and particle draw calls.
            if (dc.IsParticle != activeIsParticleMode)
            {
                if (dc.IsParticle)
                {
                    _particleVertexBufferBindingBuf[0] = new SDL3.SDL.GPUBufferBinding
                    {
                        Buffer = _particleRenderer.UnitQuadVertexBuffer,
                        Offset = 0
                    };
                    _particleVertexBufferBindingBuf[1] = new SDL3.SDL.GPUBufferBinding
                    {
                        Buffer = _particleRenderer.InstanceBuffer,
                        Offset = 0
                    };
                    SDL3.SDL.BindGPUVertexBuffers(activeRenderPass, 0, _particleVertexBufferBindingBuf, 2);
                }
                else
                {
                    _vertexBufferBindingBuf[0] = new SDL3.SDL.GPUBufferBinding { Buffer = _vertexBuffer, Offset = 0 };
                    SDL3.SDL.BindGPUVertexBuffers(activeRenderPass, 0, _vertexBufferBindingBuf, 1);
                }

                activeIsParticleMode = dc.IsParticle;
            }

            if (dc.Pipeline != activePipeline)
            {
                SDL3.SDL.BindGPUGraphicsPipeline(activeRenderPass, dc.Pipeline);
                activePipeline = dc.Pipeline;
            }

            var resolvedTexture = dc.ResolvedTextureHandle;
            if (!samplerBound || resolvedTexture != activeTexture || dc.ScaleMode != activeScaleMode)
            {
                if (resolvedTexture == nint.Zero && !_zeroHandleWarningLoggedThisFrame && !dc.IsParticle)
                {
                    _logger.LogWarning("Draw call submitted with a zero texture handle; falling back to white texture");
                    _zeroHandleWarningLoggedThisFrame = true;
                }

                _textureSamplerBindingBuf[0] = new SDL3.SDL.GPUTextureSamplerBinding
                {
                    Texture = resolvedTexture != nint.Zero ? resolvedTexture : _whiteTexture,
                    Sampler = dc.ScaleMode == TextureScaleMode.Nearest ? _samplerNearest : _sampler
                };
                SDL3.SDL.BindGPUFragmentSamplers(activeRenderPass, 0, _textureSamplerBindingBuf, 1);
                samplerBound = true;
                activeTexture = resolvedTexture;
                activeScaleMode = dc.ScaleMode;
            }

            if (!scissorBound ||
                dc.Scissor.X != activeScissor.X || dc.Scissor.Y != activeScissor.Y ||
                dc.Scissor.W != activeScissor.W || dc.Scissor.H != activeScissor.H)
            {
                activeScissor = dc.Scissor;
                scissorBound = true;
                SDL3.SDL.SetGPUScissor(activeRenderPass, ref activeScissor);
            }

            if (dc.IsParticle)
            {
                // 6 indices = one quad from the static index buffer; instanceCount drives the draw.
                // firstInstance offsets into the instance buffer uploaded by SDL3ParticleRenderer.
                SDL3.SDL.DrawGPUIndexedPrimitives(
                    activeRenderPass,
                    6,
                    (uint)dc.ParticleInstanceCount,
                    0,
                    0,
                    (uint)dc.ParticleFirstInstance);
            }
            else
            {
                int firstIndex = SDL3BatchRenderer.VertexOffsetToFirstIndex(dc.FirstVertex);
                int indexCount = SDL3BatchRenderer.IndicesToDraw(dc.VertexCount);
                SDL3.SDL.DrawGPUIndexedPrimitives(activeRenderPass, (uint)indexCount, 1, (uint)firstIndex, 0, 0);
            }
        }

        if (activeRenderPass != nint.Zero)
            SDL3.SDL.EndGPURenderPass(activeRenderPass);

        _pendingDrawCalls.Clear();
    }

    /// <summary>
    /// Pushes the view-projection uniform to the GPU for the current render pass.
    /// Computes the orthographic projection from the target dimensions so render targets
    /// with different sizes get a correctly mapped coordinate space.
    /// </summary>
    /// <remarks>
    /// Called once per render pass, not per draw call. Camera or projection changes
    /// made after the pass begins will not take effect until the next render pass
    /// (triggered by a render-target switch or a new frame).
    /// </remarks>
    private void PushUniformData(nint commandBuffer, Matrix4x4 viewProjection)
    {
        unsafe
        {
            SDL3.SDL.PushGPUVertexUniformData(
                commandBuffer,
                0,
                (nint)(&viewProjection),
                (uint)sizeof(Matrix4x4)
            );
        }
    }

    /// <summary>
    /// Computes the view-projection matrix using the camera current at the time of the call.
    /// Must be called when a draw call is enqueued (not when the render pass executes), so the
    /// camera state in effect at <c>DrawX</c>/<c>EnqueueParticleDrawCall</c> time is captured,
    /// even though GPU submission happens later in <see cref="ExecuteDrawCalls"/>.
    /// </summary>
    private Matrix4x4 ComputeViewProjection(int targetWidth, int targetHeight)
    {
        var viewMatrix = _stateManager.Camera?.GetViewMatrix() ?? Matrix4x4.Identity;
        if (_nativeUIActive)
            viewMatrix *= _uiMatrix;

        var projection = Matrix4x4.CreateOrthographicOffCenter(0, targetWidth, targetHeight, 0, -1, 1);
        return viewMatrix * projection;
    }

    private SDL3.SDL.Rect ComputeScissor(int targetWidth, int targetHeight) =>
        MapScissor(_stateManager.CurrentScissorRect, targetWidth, targetHeight, _nativeUIActive ? _uiTransform : null);

    /// <summary>
    /// Converts the scissor rectangle, in the units draws are issued in, to target pixels. Without a UI
    /// transform the rectangle is used as is; with one it is mapped and kept inside the target.
    /// </summary>
    internal static SDL3.SDL.Rect MapScissor(Rectangle? scissor, int targetWidth, int targetHeight, UITransform? transform)
    {
        if (!scissor.HasValue)
            return new SDL3.SDL.Rect { X = 0, Y = 0, W = targetWidth, H = targetHeight };

        var rect = scissor.Value;
        var topLeft = new Vector2(rect.X, rect.Y);
        var bottomRight = new Vector2(rect.X + rect.Width, rect.Y + rect.Height);

        if (transform is { } ui)
        {
            topLeft = ui.Apply(topLeft);
            bottomRight = ui.Apply(bottomRight);
        }

        int x = (int)MathF.Round(topLeft.X);
        int y = (int)MathF.Round(topLeft.Y);
        int r = (int)MathF.Round(bottomRight.X);
        int b = (int)MathF.Round(bottomRight.Y);

        if (transform.HasValue)
        {
            x = Math.Clamp(x, 0, targetWidth);
            y = Math.Clamp(y, 0, targetHeight);
            r = Math.Clamp(r, x, targetWidth);
            b = Math.Clamp(b, y, targetHeight);
        }

        return new SDL3.SDL.Rect { X = x, Y = y, W = r - x, H = b - y };
    }

    /// <remarks>
    /// Must be dispatched on the game loop thread. If the event bus ever changes to
    /// cross-thread dispatch, <c>_viewportWidth</c>/<c>_viewportHeight</c> will need
    /// atomic or lock-based synchronization to prevent torn reads during rendering.
    /// </remarks>
    private void OnWindowResized(WindowResizedEvent evt)
    {
        if (evt.Width <= 0 || evt.Height <= 0)
        {
            _logger.LogDebug("Ignoring degenerate resize event: {Width}x{Height}", evt.Width, evt.Height);
            return;
        }

        _pendingViewportWidth = evt.Width;
        _pendingViewportHeight = evt.Height;
        _viewportResizePending = true;

        if (_renderTargetManager.UsePostProcessing)
            _postProcessingResizePending = true;

        _logger.LogInformation("Viewport resize pending: {Width}x{Height}",
            evt.Width, evt.Height);
    }

    private void SyncViewport()
    {
        if (_viewport == null)
            return;

        var outputWidth = (int)_frameManager.SwapchainWidth;
        var outputHeight = (int)_frameManager.SwapchainHeight;
        if (outputWidth <= 0 || outputHeight <= 0)
            return;

        if (!SDL3.SDL.GetWindowSize(_window, out var windowWidth, out var windowHeight) ||
            windowWidth <= 0 || windowHeight <= 0)
        {
            windowWidth = outputWidth;
            windowHeight = outputHeight;
        }

        _viewport.Update(windowWidth, windowHeight, outputWidth, outputHeight);
    }

    private void OnWindowHidden(WindowHiddenEvent evt)
    {
        _isRenderSuspended = true;
        _logger.LogDebug("Rendering suspended (window hidden)");
    }

    private void OnWindowShown(WindowShownEvent evt)
    {
        _isRenderSuspended = false;
        _logger.LogDebug("Rendering resumed (window shown)");
    }

    private void ThrowIfNotInitialized()
    {
        if (!IsInitialized)
            throw new InvalidOperationException("GPU renderer is not initialized");
    }

    private (int Width, int Height) GetActiveViewportDimensions()
    {
        if (_renderTargetManager.CurrentRenderTarget is { } rt)
            return (rt.Width, rt.Height);
        return (Width, Height);
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 1)
            return;

        _logger.LogInformation("Disposing SDL3 GPU renderer");

        _eventBus?.Unsubscribe<WindowResizedEvent>(OnWindowResized);
        _eventBus?.Unsubscribe<WindowHiddenEvent>(OnWindowHidden);
        _eventBus?.Unsubscribe<WindowShownEvent>(OnWindowShown);

        if (_device != nint.Zero)
        {
            SDL3.SDL.WaitForGPUIdle(_device);
            _logger.LogDebug("GPU idle confirmed; draining {Count} pending texture upload(s)", _pendingUploads.Count);
            DrainPendingUploads();
            _frameManager.Dispose();
        }

        _renderTargetManager.Dispose();
        (_postProcessPipeline as IDisposable)?.Dispose();
        _batchRenderer.Dispose();
        _particleRenderer.Dispose();
        _textRenderer.Dispose();
        _vertexShader?.Dispose();
        _fragmentShader?.Dispose();
        _particleVertexShader?.Dispose();
        _particleFragmentShader?.Dispose();
        (_shaderLoader as IDisposable)?.Dispose();

        if (_device != nint.Zero)
        {
            if (_whiteTexture != nint.Zero)
            {
                SDL3.SDL.ReleaseGPUTexture(_device, _whiteTexture);
                _whiteTexture = nint.Zero;
            }

            if (_samplerNearest != nint.Zero)
            {
                SDL3.SDL.ReleaseGPUSampler(_device, _samplerNearest);
                _samplerNearest = nint.Zero;
            }

            if (_sampler != nint.Zero)
            {
                SDL3.SDL.ReleaseGPUSampler(_device, _sampler);
                _sampler = nint.Zero;
            }

            if (_vertexBuffer != nint.Zero)
            {
                SDL3.SDL.ReleaseGPUBuffer(_device, _vertexBuffer);
                _vertexBuffer = nint.Zero;
            }

            for (int i = 0; i < _blendModePipelines.Length; i++)
            {
                if (_blendModePipelines[i] != nint.Zero)
                {
                    SDL3.SDL.ReleaseGPUGraphicsPipeline(_device, _blendModePipelines[i]);
                    _blendModePipelines[i] = nint.Zero;
                }
            }

            for (int i = 0; i < _postProcessBlendModePipelines.Length; i++)
            {
                if (_postProcessBlendModePipelines[i] != nint.Zero)
                {
                    SDL3.SDL.ReleaseGPUGraphicsPipeline(_device, _postProcessBlendModePipelines[i]);
                    _postProcessBlendModePipelines[i] = nint.Zero;
                }
            }

            for (int i = 0; i < _particleBlendModePipelines.Length; i++)
            {
                if (_particleBlendModePipelines[i] != nint.Zero)
                {
                    SDL3.SDL.ReleaseGPUGraphicsPipeline(_device, _particleBlendModePipelines[i]);
                    _particleBlendModePipelines[i] = nint.Zero;
                }
            }

            for (int i = 0; i < _particlePostProcessBlendModePipelines.Length; i++)
            {
                if (_particlePostProcessBlendModePipelines[i] != nint.Zero)
                {
                    SDL3.SDL.ReleaseGPUGraphicsPipeline(_device, _particlePostProcessBlendModePipelines[i]);
                    _particlePostProcessBlendModePipelines[i] = nint.Zero;
                }
            }

            _gpuDeviceHandle?.Invalidate();

            if (_windowClaimed)
                SDL3.SDL.ReleaseWindowFromGPUDevice(_device, _window);

            SDL3.SDL.DestroyGPUDevice(_device);
            _device = nint.Zero;
        }

        if (_window != nint.Zero)
        {
            SDL3.SDL.DestroyWindow(_window);
            _window = nint.Zero;
        }

        IsInitialized = false;
    }
}