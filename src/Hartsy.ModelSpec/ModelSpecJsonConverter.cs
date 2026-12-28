using System.Text.Json;
using System.Text.Json.Serialization;

namespace Hartsy.ModelSpec;

/// <summary>Register in JsonSerializerOptions to read and write the flat metadata object.</summary>
public sealed class ModelSpecJsonConverter : JsonConverter<ModelSpecDocument>
{
    public override ModelSpecDocument Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        using JsonDocument value = JsonDocument.ParseValue(ref reader);
        return ModelSpecDocument.FromElement(value.RootElement);
    }

    public override void Write(Utf8JsonWriter writer, ModelSpecDocument value, JsonSerializerOptions options)
    {
        value.WriteTo(writer);
    }
}
