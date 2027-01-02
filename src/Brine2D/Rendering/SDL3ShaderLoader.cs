using Brine2D.Assets;
using Brine2D.Rendering;
using Brine2D.Rendering.SDL.Shaders;
using Microsoft.Extensions.Logging;

namespace Brine2D.Rendering;

/// <summary>
/// Compiles and loads HLSL shaders at runtime via SDL_ShaderCross.
/// ShaderCross transpiles HLSL to the format required by the active GPU backend
/// (SPIRV for Vulkan, DXIL for D3D12, DXBC for D3D11, MSL for Metal).
/// </summary>
public class SDL3ShaderLoader : IShaderLoader, IDisposable
{
    private readonly ILogger<SDL3ShaderLoader> _logger;
    private readonly ILoggerFactory _loggerFactory;
    private readonly nint _device;
    private readonly AssetOptions? _assetOptions;

    public SDL3ShaderLoader(ILogger<SDL3ShaderLoader> logger, ILoggerFactory loggerFactory, nint device, AssetOptions? assetOptions = null)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _loggerFactory = loggerFactory ?? throw new ArgumentNullException(nameof(loggerFactory));
        _device = device;
        _assetOptions = assetOptions;
    }

    public IShader LoadFromSource(ShaderSource source)
    {
        var driverName = SDL3.SDL.GetGPUDeviceDriver(_device);
        var format = ShaderCompiler.GetTargetFormat(driverName);

        _logger.LogDebug("Compiling {Stage} shader for {Driver} backend (target: {Target})",
            source.Stage, driverName, format);

        var compiled = source.Language switch
        {
            ShaderLanguage.HLSL => ShaderCompiler.CompileHLSL(
                System.Text.Encoding.UTF8.GetString(source.Code), source.Stage, format, source.EntryPoint),
            ShaderLanguage.SPIRV => ShaderCompiler.CompileSPIRV(source.Code, source.Stage, format, source.EntryPoint),
            _ => throw new NotSupportedException($"Unsupported shader language: {source.Language}")
        };

        return LoadFromBytecodeInternal($"{source.Stage}Shader", source.Stage, compiled.Code,
            compiled.EntryPoint, compiled.Format);
    }

    private IShader LoadFromBytecodeInternal(string name, ShaderStage stage, byte[] bytecode,
        string entryPoint, SDL3.SDL.GPUShaderFormat format)
    {
        var shader = new SDL3Shader(name, stage, _loggerFactory.CreateLogger<SDL3Shader>());

        if (!shader.Compile(_device, bytecode, entryPoint, format))
            throw new InvalidOperationException($"Failed to load shader: {name}");

        return shader;
    }

    public IShader LoadFromBytecode(string name, ShaderStage stage, byte[] bytecode, string entryPoint = "main")
    {
        var shader = new SDL3Shader(name, stage, _loggerFactory.CreateLogger<SDL3Shader>());

        if (!shader.Compile(_device, bytecode, entryPoint, SDL3.SDL.GPUShaderFormat.SPIRV))
            throw new InvalidOperationException($"Failed to load shader: {name}");

        return shader;
    }

    public async Task<IShader> LoadFromFileAsync(string path, ShaderStage stage,
        CancellationToken cancellationToken = default)
    {
        _logger.LogDebug("Loading shader from file: {Path}", path);

        var bytecode = await File.ReadAllBytesAsync(AssetPaths.Resolve(path, _assetOptions), cancellationToken);
        var extension = Path.GetExtension(path).ToLowerInvariant();

        var language = extension switch
        {
            ".hlsl" => ShaderLanguage.HLSL,
            ".spv" or ".spirv" => ShaderLanguage.SPIRV,
            _ => throw new NotSupportedException($"Unsupported shader file extension: {extension}. Use .hlsl or .spv")
        };

        var source = language == ShaderLanguage.HLSL
            ? new ShaderSource { Code = bytecode, Language = language, Stage = stage }
            : ShaderSource.FromSPIRV(bytecode, stage);

        return LoadFromSource(source);
    }

    public (IShader vertex, IShader fragment) CreateDefaultShaders()
    {
        _logger.LogInformation("Creating default shaders via ShaderCross");

        var vertexSource = ShaderSource.FromHLSL(DefaultShaders.SimpleVertexShaderHLSL, ShaderStage.Vertex, "main");
        var fragmentSource = ShaderSource.FromHLSL(DefaultShaders.SimpleFragmentShaderHLSL, ShaderStage.Fragment, "main");

        var vertex = LoadFromSource(vertexSource);
        var fragment = LoadFromSource(fragmentSource);

        _logger.LogInformation("Default shaders compiled via ShaderCross");
        return (vertex, fragment);
    }

    public void Dispose() { }
}