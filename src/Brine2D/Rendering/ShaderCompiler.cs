using System.Runtime.InteropServices;

namespace Brine2D.Rendering;

/// <summary>
/// Compiles shaders with SDL_shadercross into whichever format the active GPU backend accepts.
/// </summary>
internal static class ShaderCompiler
{
    /// <summary>
    /// A shader ready to hand to <c>SDL_CreateGPUShader</c>. The entry point can differ from the one in
    /// the source, so always create the shader with this one.
    /// </summary>
    internal readonly record struct CompiledShader(byte[] Code, SDL3.SDL.GPUShaderFormat Format, string EntryPoint);

    internal static SDL3.SDL.GPUShaderFormat GetTargetFormat(string driverName) => driverName switch
    {
        "metal" => SDL3.SDL.GPUShaderFormat.MSL,
        "direct3d12" => SDL3.SDL.GPUShaderFormat.DXIL,
        _ => SDL3.SDL.GPUShaderFormat.SPIRV
    };

    internal static CompiledShader CompileHLSL(
        string hlsl, ShaderStage stage, SDL3.SDL.GPUShaderFormat format, string entryPoint = "main")
    {
        var sourcePtr = Marshal.StringToCoTaskMemUTF8(hlsl);
        var entryPointPtr = Marshal.StringToCoTaskMemUTF8(entryPoint);
        try
        {
            var info = new SDL3.ShaderCross.HLSLInfo
            {
                Source = sourcePtr,
                Entrypoint = entryPointPtr,
                IncludeDir = IntPtr.Zero,
                Defines = IntPtr.Zero,
                ShaderStage = ToShaderCrossStage(stage),
                Props = 0
            };

            if (format == SDL3.SDL.GPUShaderFormat.DXIL)
            {
                var dxil = SDL3.ShaderCross.CompileDXILFromHLSL(ref info, out var dxilSize);
                return new(Take(dxil, dxilSize, stage, "DXIL"), format, entryPoint);
            }

            // Every other format is reached through SPIR-V.
            var spirvPtr = SDL3.ShaderCross.CompileSPIRVFromHLSL(ref info, out var spirvSize);
            var spirv = Take(spirvPtr, spirvSize, stage, "SPIR-V");

            return format == SDL3.SDL.GPUShaderFormat.SPIRV
                ? new(spirv, format, entryPoint)
                : CompileSPIRV(spirv, stage, format, entryPoint);
        }
        finally
        {
            Marshal.FreeCoTaskMem(sourcePtr);
            Marshal.FreeCoTaskMem(entryPointPtr);
        }
    }

    internal static CompiledShader CompileSPIRV(
        byte[] spirv, ShaderStage stage, SDL3.SDL.GPUShaderFormat format, string entryPoint = "main")
    {
        if (format == SDL3.SDL.GPUShaderFormat.SPIRV)
            return new(spirv, format, entryPoint);

        var handle = GCHandle.Alloc(spirv, GCHandleType.Pinned);
        var entryPointPtr = Marshal.StringToCoTaskMemUTF8(entryPoint);
        try
        {
            var info = new SDL3.ShaderCross.SPIRVInfo
            {
                ByteCode = handle.AddrOfPinnedObject(),
                ByteCodeSize = (nuint)spirv.Length,
                Entrypoint = entryPointPtr,
                ShaderStage = ToShaderCrossStage(stage),
                Props = 0
            };

            if (format == SDL3.SDL.GPUShaderFormat.DXIL)
            {
                var dxil = SDL3.ShaderCross.CompileDXILFromSPIRV(ref info, out var dxilSize);
                return new(Take(dxil, dxilSize, stage, "DXIL"), format, entryPoint);
            }

            if (format != SDL3.SDL.GPUShaderFormat.MSL)
                throw new NotSupportedException($"Cannot compile shaders to {format}.");

            // MSL is source text, returned as a null-terminated string.
            var msl = SDL3.ShaderCross.TranspileMSLFromSPIRV(ref info);
            var length = msl == IntPtr.Zero ? 0 : System.Text.Encoding.UTF8.GetByteCount(Marshal.PtrToStringUTF8(msl)!);

            // "main" is reserved in MSL, so the transpiler renames that function to "main0".
            return new(Take(msl, (nuint)length, stage, "MSL"), format, entryPoint == "main" ? "main0" : entryPoint);
        }
        finally
        {
            handle.Free();
            Marshal.FreeCoTaskMem(entryPointPtr);
        }
    }

    // Copies an SDL-allocated result into managed memory and frees the original.
    private static byte[] Take(nint result, nuint size, ShaderStage stage, string format)
    {
        if (result == IntPtr.Zero || size == 0)
            throw new InvalidOperationException(
                $"ShaderCross failed to compile the {stage} shader to {format}: {SDL3.SDL.GetError()}");

        var bytes = new byte[size];
        Marshal.Copy(result, bytes, 0, (int)size);
        SDL3.SDL.Free(result);
        return bytes;
    }

    private static SDL3.ShaderCross.ShaderStage ToShaderCrossStage(ShaderStage stage) => stage switch
    {
        ShaderStage.Vertex => SDL3.ShaderCross.ShaderStage.Vertex,
        ShaderStage.Fragment => SDL3.ShaderCross.ShaderStage.Fragment,
        _ => throw new ArgumentOutOfRangeException(nameof(stage), stage, "Unsupported shader stage")
    };
}
