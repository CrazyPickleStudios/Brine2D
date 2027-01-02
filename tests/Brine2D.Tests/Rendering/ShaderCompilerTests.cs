using System.Text;
using Brine2D.Rendering;
using Brine2D.Rendering.SDL.PostProcessing.Effects;
using Brine2D.Rendering.SDL.Shaders;

namespace Brine2D.Tests.Rendering;

/// <summary>
/// Compiles every built-in shader for each GPU backend. ShaderCross does this without a GPU device,
/// so the Metal output can be checked on any platform.
/// </summary>
public class ShaderCompilerTests
{
    private static readonly Dictionary<string, (string Source, ShaderStage Stage)> Shaders = new()
    {
        ["sprite vertex"] = (DefaultShaders.SimpleVertexShaderHLSL, ShaderStage.Vertex),
        ["sprite fragment"] = (DefaultShaders.SimpleFragmentShaderHLSL, ShaderStage.Fragment),
        ["particle vertex"] = (ParticleShaders.ParticleVertexShaderHLSL, ShaderStage.Vertex),
        ["particle fragment"] = (ParticleShaders.ParticleFragmentShaderHLSL, ShaderStage.Fragment),
        ["blur vertex"] = (BlurEffect.BlurVertexShaderHLSL, ShaderStage.Vertex),
        ["blur fragment"] = (BlurEffect.BlurFragmentShaderHLSL, ShaderStage.Fragment),
        ["grayscale vertex"] = (GrayscaleEffect.GrayscaleVertexShaderHLSL, ShaderStage.Vertex),
        ["grayscale fragment"] = (GrayscaleEffect.GrayscaleFragmentShaderHLSL, ShaderStage.Fragment)
    };

    public static TheoryData<string> ShaderNames => new(Shaders.Keys);

    [Theory]
    [MemberData(nameof(ShaderNames))]
    public void CompileHLSL_ForMetal_ReturnsSourceContainingTheReportedEntryPoint(string name)
    {
        var (source, stage) = Shaders[name];

        var compiled = ShaderCompiler.CompileHLSL(source, stage, SDL3.SDL.GPUShaderFormat.MSL);

        Assert.Equal(SDL3.SDL.GPUShaderFormat.MSL, compiled.Format);
        var msl = Encoding.UTF8.GetString(compiled.Code);
        Assert.Contains("#include <metal_stdlib>", msl);
        Assert.Contains($" {compiled.EntryPoint}(", msl);
    }

    [Theory]
    [MemberData(nameof(ShaderNames))]
    public void CompileHLSL_ForVulkan_ReturnsSpirv(string name)
    {
        var (source, stage) = Shaders[name];

        var compiled = ShaderCompiler.CompileHLSL(source, stage, SDL3.SDL.GPUShaderFormat.SPIRV);

        Assert.Equal(0x07230203u, BitConverter.ToUInt32(compiled.Code));
        Assert.Equal("main", compiled.EntryPoint);
    }

    [Theory]
    [MemberData(nameof(ShaderNames))]
    public void CompileHLSL_ForDirect3D12_ReturnsDxil(string name)
    {
        var (source, stage) = Shaders[name];

        var compiled = ShaderCompiler.CompileHLSL(source, stage, SDL3.SDL.GPUShaderFormat.DXIL);

        Assert.Equal("DXBC", Encoding.ASCII.GetString(compiled.Code, 0, 4));
        Assert.Equal("main", compiled.EntryPoint);
    }

    [Theory]
    [InlineData("vulkan", SDL3.SDL.GPUShaderFormat.SPIRV)]
    [InlineData("metal", SDL3.SDL.GPUShaderFormat.MSL)]
    [InlineData("direct3d12", SDL3.SDL.GPUShaderFormat.DXIL)]
    public void GetTargetFormat_ReturnsTheFormatTheDriverAccepts(string driver, SDL3.SDL.GPUShaderFormat expected)
        => Assert.Equal(expected, ShaderCompiler.GetTargetFormat(driver));
}
