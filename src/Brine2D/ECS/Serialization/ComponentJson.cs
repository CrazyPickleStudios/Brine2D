using System.ComponentModel;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace Brine2D.ECS.Serialization;

/// <summary>
/// Support for the generated component serializers. Not intended to be used directly.
/// </summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public sealed class ComponentJson
{
    private readonly IReadOnlyList<JsonConverter> _userConverters;

    internal ComponentJson(JsonSerializerOptions options, IReadOnlyList<JsonConverter> userConverters)
    {
        Options = options;
        _userConverters = userConverters;
    }

    /// <summary>The serializer's options.</summary>
    public JsonSerializerOptions Options { get; }

    /// <summary>Whether a converter registered on the serializer handles a type.</summary>
    public bool HasConverter(Type type)
    {
        for (var i = 0; i < _userConverters.Count; i++)
        {
            if (_userConverters[i].CanConvert(type)) return true;
        }

        return false;
    }

    /// <summary>Writes a value through System.Text.Json, for types the generator does not handle.</summary>
    public void Write<T>(Utf8JsonWriter writer, T value)
    {
        if (TryGetTypeInfo<T>(out var typeInfo))
        {
            JsonSerializer.Serialize(writer, value, typeInfo);
            return;
        }

        Trace.TraceWarning($"[Brine2D] A value of type '{typeof(T).Name}' was not saved: no JSON metadata is available for it.");
        writer.WriteNullValue();
    }

    /// <summary>Reads a value through System.Text.Json, for types the generator does not handle.</summary>
    public T? Read<T>(JsonElement source)
        => source.ValueKind != JsonValueKind.Null && TryGetTypeInfo<T>(out var typeInfo)
            ? source.Deserialize(typeInfo)
            : default;

    /// <summary>Reads a value with a converter.</summary>
    public T? Read<T>(JsonConverter<T> converter, JsonElement source)
    {
        var reader = new Utf8JsonReader(Encoding.UTF8.GetBytes(source.GetRawText()));
        reader.Read();
        return converter.Read(ref reader, typeof(T), Options);
    }

    /// <summary>Writes a number, including infinity and NaN.</summary>
    public static void WriteNumber(Utf8JsonWriter writer, float value)
    {
        if (float.IsFinite(value)) writer.WriteNumberValue(value);
        else WriteNonFinite(writer, value);
    }

    /// <inheritdoc cref="WriteNumber(Utf8JsonWriter, float)"/>
    public static void WriteNumber(Utf8JsonWriter writer, double value)
    {
        if (double.IsFinite(value)) writer.WriteNumberValue(value);
        else WriteNonFinite(writer, value);
    }

    /// <summary>Reads a number written by <see cref="WriteNumber(Utf8JsonWriter, float)"/>.</summary>
    public static float ReadSingle(JsonElement source)
        => source.ValueKind == JsonValueKind.String ? (float)ReadNonFinite(source) : source.GetSingle();

    /// <inheritdoc cref="ReadSingle"/>
    public static double ReadDouble(JsonElement source)
        => source.ValueKind == JsonValueKind.String ? ReadNonFinite(source) : source.GetDouble();

    private static void WriteNonFinite(Utf8JsonWriter writer, double value)
        => writer.WriteStringValue(double.IsNaN(value) ? "NaN" : value > 0 ? "Infinity" : "-Infinity");

    private static double ReadNonFinite(JsonElement source) => source.GetString() switch
    {
        "Infinity" => double.PositiveInfinity,
        "-Infinity" => double.NegativeInfinity,
        "NaN" => double.NaN,
        var other => throw new JsonException($"'{other}' is not a number.")
    };

    // Uses the resolver on the options (a source-generated context), or reflection where .NET allows it.
    [UnconditionalSuppressMessage("Trimming", "IL2026",
        Justification = "The reflection resolver is only created when JsonSerializer.IsReflectionEnabledByDefault.")]
    [UnconditionalSuppressMessage("AOT", "IL3050",
        Justification = "The reflection resolver is only created when JsonSerializer.IsReflectionEnabledByDefault.")]
    private bool TryGetTypeInfo<T>([NotNullWhen(true)] out JsonTypeInfo<T>? typeInfo)
    {
        if (Options.TypeInfoResolver is null && JsonSerializer.IsReflectionEnabledByDefault)
            Options.TypeInfoResolver = new DefaultJsonTypeInfoResolver();

        typeInfo = Options.TypeInfoResolver is not null && Options.TryGetTypeInfo(typeof(T), out var info)
            ? (JsonTypeInfo<T>)info
            : null;

        return typeInfo is not null;
    }
}
