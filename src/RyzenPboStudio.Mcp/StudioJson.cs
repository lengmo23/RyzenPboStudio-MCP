using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace RyzenPboStudio.Mcp;

/// <summary>JSON metadata generated at build time, because a native build has no reflection-based serializer.</summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.SnakeCaseLower, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(int))]
[JsonSerializable(typeof(long))]
[JsonSerializable(typeof(bool))]
[JsonSerializable(typeof(string))]
[JsonSerializable(typeof(int?))]
[JsonSerializable(typeof(long?))]
[JsonSerializable(typeof(bool?))]
[JsonSerializable(typeof(int[]))]
[JsonSerializable(typeof(string[]))]
[JsonSerializable(typeof(CoreCo[]))]
[JsonSerializable(typeof(CsCell[]))]
[JsonSerializable(typeof(TestStep[]))]
[JsonSerializable(typeof(MemValue[]))]
internal sealed partial class StudioJson : JsonSerializerContext
{
    private static readonly JsonWriterOptions Relaxed = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <summary>Request parameters; null values are left out.</summary>
    public static JsonObject Args(params (string Name, object? Value)[] args)
    {
        var o = new JsonObject();
        foreach (var (name, value) in args)
            if (value != null) o[name] = JsonSerializer.SerializeToNode(value, value.GetType(), Default);
        return o;
    }

    public static byte[] Write(Action<Utf8JsonWriter> write)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, Relaxed)) write(writer);
        return stream.ToArray();
    }
}
