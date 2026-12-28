using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Hartsy.ModelSpec.NewtonsoftJson;

/// <summary>Register on the serializer that owns a metadata property. Date-like strings must remain strings.</summary>
public sealed class ModelSpecNewtonsoftConverter : JsonConverter<ModelSpecDocument>
{
    public override ModelSpecDocument? ReadJson(JsonReader reader, Type objectType, ModelSpecDocument? existingValue, bool hasExistingValue, JsonSerializer serializer)
    {
        if (reader.TokenType == JsonToken.Null)
            return null;
        if (reader.TokenType != JsonToken.StartObject)
            throw new JsonSerializationException("Expected a metadata object.");

        DateParseHandling original = reader.DateParseHandling;
        try
        {
            reader.DateParseHandling = DateParseHandling.None;
            JObject value = JObject.Load(reader, new JsonLoadSettings { DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error });
            // A pre-tokenized date or floating-point value may already have lost its original representation.
            // Refuse to persist a rounded or coerced value. Raw JSON can be handed directly to the core reader.
            CheckTokens(value);
            return ModelSpecDocument.Parse(value.ToString(Formatting.None));
        }
        finally
        {
            reader.DateParseHandling = original;
        }
    }

    public override void WriteJson(JsonWriter writer, ModelSpecDocument? value, JsonSerializer serializer)
    {
        if (value is null)
        {
            writer.WriteNull();
            return;
        }
        using StringReader text = new(value.ToJson());
        using JsonTextReader reader = new(text) { DateParseHandling = DateParseHandling.None };
        JObject metadata = JObject.Load(reader, new JsonLoadSettings { DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error });
        CheckTokens(metadata);
        metadata.WriteTo(writer);
    }

    private static void CheckTokens(JObject metadata)
    {
        if (metadata.Descendants().Any(token => token.Type is not (JTokenType.Object or JTokenType.Array or JTokenType.Property or JTokenType.Integer or JTokenType.Boolean or JTokenType.String or JTokenType.Null)))
            throw new JsonSerializationException("Metadata contains a potentially coerced value. Use ModelSpecDocument.Parse and ToJson on raw JSON.");
    }
}
