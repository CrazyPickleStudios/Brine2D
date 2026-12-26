using Microsoft.Extensions.Logging;
using System.Runtime.InteropServices;

namespace Brine2D.Rendering.SDL.PostProcessing;

/// <summary>
/// Helper for rendering full-screen quads for post-processing effects.
/// </summary>
internal static class FullScreenQuad
{
    /// <summary>
    /// Blit a source texture to a target texture using GPU blit operation.
    /// </summary>
    public static void Blit(nint commandBuffer, nint sourceTexture, nint targetTexture, int width, int height, ILogger? logger = null)
    {
        Blit(commandBuffer, sourceTexture, targetTexture, width, height, width, height, logger);
    }

    /// <summary>
    /// Blit a source texture to a target texture, allowing different source and destination dimensions.
    /// </summary>
    public static void Blit(nint commandBuffer, nint sourceTexture, nint targetTexture, int sourceWidth, int sourceHeight, int destWidth, int destHeight, ILogger? logger = null)
    {
        Blit(commandBuffer, sourceTexture, targetTexture, 0, 0, sourceWidth, sourceHeight, 0, 0, destWidth, destHeight, logger);
    }

    /// <summary>
    /// Blit a source texture region to a target texture region, allowing independent source and
    /// destination offsets and dimensions. Used for letterbox/pillarbox centering, where the
    /// destination rect is smaller than the full target texture.
    /// </summary>
    public static void Blit(
        nint commandBuffer,
        nint sourceTexture,
        nint targetTexture,
        int sourceX,
        int sourceY,
        int sourceWidth,
        int sourceHeight,
        int destX,
        int destY,
        int destWidth,
        int destHeight,
        ILogger? logger = null,
        SDL3.SDL.GPUFilter filter = SDL3.SDL.GPUFilter.Linear)
    {
        logger?.LogDebug("FullScreenQuad.Blit: Starting blit");

        var blitInfo = new SDL3.SDL.GPUBlitInfo
        {
            Source = new SDL3.SDL.GPUBlitRegion
            {
                Texture = sourceTexture,
                MipLevel = 0,
                LayerOrDepthPlane = 0,
                X = (uint)sourceX,
                Y = (uint)sourceY,
                W = (uint)sourceWidth,
                H = (uint)sourceHeight
            },
            Destination = new SDL3.SDL.GPUBlitRegion
            {
                Texture = targetTexture,
                MipLevel = 0,
                LayerOrDepthPlane = 0,
                X = (uint)destX,
                Y = (uint)destY,
                W = (uint)destWidth,
                H = (uint)destHeight
            },
            LoadOp = SDL3.SDL.GPULoadOp.DontCare,
            ClearColor = new SDL3.SDL.FColor { R = 0, G = 0, B = 0, A = 1 },
            FlipMode = SDL3.SDL.FlipMode.None,
            Filter = filter,
            Cycle = false
        };

        SDL3.SDL.BlitGPUTexture(commandBuffer, ref blitInfo);
    }

    /// <summary>
    /// Clears an entire target texture to a solid color via a render pass. Used to fill
    /// letterbox/pillarbox bars before blitting the scaled-to-fit image into a centered
    /// sub-rect, since <see cref="Blit"/>'s <c>ClearColor</c> only affects the destination
    /// blit region, not the full texture.
    /// </summary>
    public static void Clear(nint commandBuffer, nint targetTexture, int width, int height, Brine2D.Core.Color color, ILogger? logger = null)
    {
        logger?.LogDebug("FullScreenQuad.Clear: Clearing {Width}x{Height} to {Color}", width, height, color);

        var colorTargetInfo = new SDL3.SDL.GPUColorTargetInfo
        {
            Texture = targetTexture,
            MipLevel = 0,
            LayerOrDepthPlane = 0,
            ClearColor = new SDL3.SDL.FColor
            {
                R = color.R / 255f,
                G = color.G / 255f,
                B = color.B / 255f,
                A = color.A / 255f
            },
            LoadOp = SDL3.SDL.GPULoadOp.Clear,
            StoreOp = SDL3.SDL.GPUStoreOp.Store,
            ResolveTexture = IntPtr.Zero,
            ResolveMipLevel = 0,
            ResolveLayer = 0,
            Cycle = false,
            CycleResolveTexture = false
        };

        var colorTargets = new[] { colorTargetInfo };
        var colorTargetHandle = GCHandle.Alloc(colorTargets, GCHandleType.Pinned);

        try
        {
            var renderPass = SDL3.SDL.BeginGPURenderPass(
                commandBuffer,
                colorTargetHandle.AddrOfPinnedObject(),
                1,
                IntPtr.Zero);

            if (renderPass == nint.Zero)
            {
                throw new InvalidOperationException($"Failed to begin render pass: {SDL3.SDL.GetError()}");
            }

            SDL3.SDL.EndGPURenderPass(renderPass);
        }
        finally
        {
            colorTargetHandle.Free();
        }
    }

    /// <summary>
    /// Render a full-screen quad with a custom shader pipeline (no uniforms).
    /// </summary>
    public static void RenderWithShader(
        nint commandBuffer,
        nint sourceTexture,
        nint targetTexture,
        nint pipeline,
        nint sampler,
        int width,
        int height,
        ILogger? logger = null)
    {
        logger?.LogDebug("FullScreenQuad.RenderWithShader: Starting");

        var colorTargetInfo = new SDL3.SDL.GPUColorTargetInfo
        {
            Texture = targetTexture,
            MipLevel = 0,
            LayerOrDepthPlane = 0,
            ClearColor = new SDL3.SDL.FColor { R = 0, G = 0, B = 0, A = 1 },
            LoadOp = SDL3.SDL.GPULoadOp.DontCare,
            StoreOp = SDL3.SDL.GPUStoreOp.Store,
            ResolveTexture = IntPtr.Zero,
            ResolveMipLevel = 0,
            ResolveLayer = 0,
            Cycle = false,
            CycleResolveTexture = false
        };

        var colorTargets = new[] { colorTargetInfo };
        var colorTargetHandle = GCHandle.Alloc(colorTargets, GCHandleType.Pinned);

        try
        {
            var renderPass = SDL3.SDL.BeginGPURenderPass(
                commandBuffer,
                colorTargetHandle.AddrOfPinnedObject(),
                1,
                IntPtr.Zero);

            if (renderPass == nint.Zero)
            {
                throw new InvalidOperationException($"Failed to begin render pass: {SDL3.SDL.GetError()}");
            }

            try
            {
                SDL3.SDL.BindGPUGraphicsPipeline(renderPass, pipeline);

                var textureBinding = new SDL3.SDL.GPUTextureSamplerBinding
                {
                    Texture = sourceTexture,
                    Sampler = sampler
                };
                SDL3.SDL.BindGPUFragmentSamplers(renderPass, 0, new[] { textureBinding }, 1);

                var viewport = new SDL3.SDL.GPUViewport
                {
                    X = 0,
                    Y = 0,
                    W = width,
                    H = height,
                    MinDepth = 0.0f,
                    MaxDepth = 1.0f
                };
                SDL3.SDL.SetGPUViewport(renderPass, ref viewport);

                var scissor = new SDL3.SDL.Rect { X = 0, Y = 0, W = width, H = height };
                SDL3.SDL.SetGPUScissor(renderPass, ref scissor);

                SDL3.SDL.DrawGPUPrimitives(renderPass, 3, 1, 0, 0);
            }
            finally
            {
                SDL3.SDL.EndGPURenderPass(renderPass);
            }
        }
        finally
        {
            colorTargetHandle.Free();
        }
    }

    /// <summary>
    /// Render a full-screen quad with a custom shader pipeline and uniforms.
    /// Pushes fragment uniform data AFTER BeginGPURenderPass (SDL3 GPU requirement).
    /// </summary>
    public static void RenderWithShaderAndUniforms<T>(
        nint commandBuffer,
        nint sourceTexture,
        nint targetTexture,
        nint pipeline,
        nint sampler,
        T uniforms,
        int width,
        int height,
        ILogger? logger = null) where T : struct
    {
        logger?.LogDebug("FullScreenQuad.RenderWithShaderAndUniforms: Starting");

        var colorTargetInfo = new SDL3.SDL.GPUColorTargetInfo
        {
            Texture = targetTexture,
            MipLevel = 0,
            LayerOrDepthPlane = 0,
            ClearColor = new SDL3.SDL.FColor { R = 0, G = 0, B = 0, A = 1 },
            LoadOp = SDL3.SDL.GPULoadOp.DontCare,
            StoreOp = SDL3.SDL.GPUStoreOp.Store,
            ResolveTexture = IntPtr.Zero,
            ResolveMipLevel = 0,
            ResolveLayer = 0,
            Cycle = false,
            CycleResolveTexture = false
        };

        var colorTargets = new[] { colorTargetInfo };
        var colorTargetHandle = GCHandle.Alloc(colorTargets, GCHandleType.Pinned);

        try
        {
            var renderPass = SDL3.SDL.BeginGPURenderPass(
                commandBuffer,
                colorTargetHandle.AddrOfPinnedObject(),
                1,
                IntPtr.Zero);

            if (renderPass == nint.Zero)
            {
                throw new InvalidOperationException($"Failed to begin render pass: {SDL3.SDL.GetError()}");
            }

            try
            {
                SDL3.SDL.BindGPUGraphicsPipeline(renderPass, pipeline);

                // Uniforms must be pushed after BeginGPURenderPass
                unsafe
                {
                    var data = uniforms;
                    var dataPtr = (nint)(&data);
                    SDL3.SDL.PushGPUFragmentUniformData(
                        commandBuffer,
                        0,
                        dataPtr,
                        (uint)Marshal.SizeOf<T>()
                    );
                }

                var textureBinding = new SDL3.SDL.GPUTextureSamplerBinding
                {
                    Texture = sourceTexture,
                    Sampler = sampler
                };
                SDL3.SDL.BindGPUFragmentSamplers(renderPass, 0, new[] { textureBinding }, 1);

                var viewport = new SDL3.SDL.GPUViewport
                {
                    X = 0,
                    Y = 0,
                    W = width,
                    H = height,
                    MinDepth = 0.0f,
                    MaxDepth = 1.0f
                };
                SDL3.SDL.SetGPUViewport(renderPass, ref viewport);

                var scissor = new SDL3.SDL.Rect { X = 0, Y = 0, W = width, H = height };
                SDL3.SDL.SetGPUScissor(renderPass, ref scissor);

                SDL3.SDL.DrawGPUPrimitives(renderPass, 3, 1, 0, 0);
            }
            finally
            {
                SDL3.SDL.EndGPURenderPass(renderPass);
            }
        }
        finally
        {
            colorTargetHandle.Free();
        }
    }
}