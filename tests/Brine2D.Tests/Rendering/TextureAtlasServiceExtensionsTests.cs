using Brine2D.Rendering.SDL;
using Brine2D.Rendering.TextureAtlas;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace Brine2D.Tests.Rendering;

public class TextureAtlasServiceExtensionsTests
{
    [Fact]
    public void AddTextureAtlasing_RegistersBuilderFactory_ThatCreatesFreshBuilders()
    {
        var services = new ServiceCollection();
        services.AddTransient(_ => Substitute.For<ITextureAtlasBuilder>());
        services.AddTextureAtlasing();

        using var provider = services.BuildServiceProvider();
        var factory = provider.GetRequiredService<Func<ITextureAtlasBuilder>>();

        Assert.NotSame(factory(), factory());
    }
}
