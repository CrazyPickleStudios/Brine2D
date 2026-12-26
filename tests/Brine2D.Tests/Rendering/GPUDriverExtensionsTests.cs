using Brine2D.Rendering;

namespace Brine2D.Tests.Rendering;

public class GPUDriverExtensionsTests
{
    [Theory]
    [InlineData(GPUDriver.Vulkan, "vulkan")]
    [InlineData(GPUDriver.D3D12, "direct3d12")]
    [InlineData(GPUDriver.Metal, "metal")]
    public void ToSDL3DriverName_ReturnsTheNameSdlExpects(GPUDriver driver, string expected)
    {
        Assert.Equal(expected, driver.ToSDL3DriverName());
    }

    [Fact]
    public void ToSDL3DriverName_Auto_ReturnsNullSoSdlChooses()
    {
        Assert.Null(GPUDriver.Auto.ToSDL3DriverName());
    }

    [Fact]
    public void ToSDL3DriverName_UnknownValue_ReturnsNull()
    {
        Assert.Null(((GPUDriver)99).ToSDL3DriverName());
    }
}
