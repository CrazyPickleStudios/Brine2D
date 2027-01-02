using System.Collections.Immutable;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Brine2D.Generators;

/// <summary>
/// Writes the save and load code for every component class in the compilation, and registers it
/// when the assembly loads.
/// </summary>
[Generator]
public sealed class ComponentSerializerGenerator : IIncrementalGenerator
{
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var components = context.SyntaxProvider
            .CreateSyntaxProvider(
                static (node, _) => node is ClassDeclarationSyntax { BaseList: not null },
                static (ctx, token) => ctx.SemanticModel.GetDeclaredSymbol(ctx.Node, token) as INamedTypeSymbol)
            .Where(static symbol => symbol is not null && IsConcreteComponent(symbol))
            .Collect();

        context.RegisterSourceOutput(components, static (output, symbols) => Emit(output, symbols!));
    }

    private static bool IsConcreteComponent(INamedTypeSymbol type)
    {
        if (type.IsAbstract) return false;

        for (var current = type.BaseType; current is not null; current = current.BaseType)
        {
            if (current.ToDisplayString() == "Brine2D.ECS.Component")
                return true;
        }

        return false;
    }

    private static void Emit(SourceProductionContext output, ImmutableArray<INamedTypeSymbol> symbols)
    {
        var writer = new SerializerWriter(output);

        foreach (var type in symbols
                     .Distinct<INamedTypeSymbol>(SymbolEqualityComparer.Default)
                     .OrderBy(t => t.ToDisplayString(), System.StringComparer.Ordinal))
        {
            writer.AddComponent(type);
        }

        if (writer.Build() is { } source)
            output.AddSource("BrineComponentSerializers.g.cs", source);
    }
}
