using SDL3;

namespace Brine2D.Tests.Rendering;

internal static class TextTestFonts
{
    public const string GpuCollection = "GPU text";

    public const string CjkFontPath = @"C:\Windows\Fonts\msyh.ttc";
    public const string ArabicFontPath = @"C:\Windows\Fonts\arial.ttf";
    public const string EmojiFontPath = @"C:\Windows\Fonts\seguiemj.ttf";

    public static string ExtractNotoSans()
    {
        using var stream = typeof(Brine2D.Rendering.SDL3Font).Assembly
                               .GetManifestResourceStream("Brine2D.SDL.Fonts.NotoSans-Regular.ttf")
                           ?? throw new InvalidOperationException("Embedded Noto Sans font not found");

        var path = Path.Combine(Path.GetTempPath(), $"Brine2D.Tests.Font.{Guid.NewGuid():N}.ttf");
        using var file = File.Create(path);
        stream.CopyTo(file);

        return path;
    }

    public static string ExtractEmbeddedFont(string fileName, List<string> tempFiles)
    {
        using var stream = typeof(Brine2D.Rendering.SDL3Font).Assembly
                               .GetManifestResourceStream("Brine2D.SDL.Fonts." + fileName)
                           ?? throw new InvalidOperationException($"Embedded font {fileName} not found");

        var path = Path.Combine(Path.GetTempPath(), $"Brine2D.Tests.Font.{Guid.NewGuid():N}.ttf");
        using (var file = File.Create(path))
            stream.CopyTo(file);

        tempFiles.Add(path);
        return path;
    }

    private static readonly Lazy<bool> VideoReady = new(() =>
        SDL.Init(SDL.InitFlags.Video) ||
        (SDL.SetHint(SDL.Hints.VideoDriver, "dummy") && SDL.Init(SDL.InitFlags.Video)));

    public static nint TryCreateHeadlessGpuDevice()
    {
        try
        {
            if (!VideoReady.Value)
                return 0;

            return SDL.CreateGPUDevice(
                SDL.GPUShaderFormat.SPIRV | SDL.GPUShaderFormat.DXIL | SDL.GPUShaderFormat.MSL,
                false,
                null);
        }
        catch
        {
            return 0;
        }
    }
}
