using System.Collections.Frozen;
using System.Text.Json;

namespace Hartsy.ModelSpec;

public enum Problem { ExpectedString, UnknownValue, TooLong, InvalidGeometry, InvalidWeight, InvalidKey }

public sealed record Diagnostic(string Key, Problem Problem);

public sealed record EditResult(ModelSpecDocument? Document, IReadOnlyList<Diagnostic> Errors)
{
    public bool Success => Document is not null;
}

/// <summary>Immutable flat metadata with opaque JSON values retained for forward compatibility.</summary>
public sealed class ModelSpecDocument
{
    private readonly Dictionary<string, JsonElement> fields;

    public PromptFacts Prompt { get; }
    public IReadOnlyList<Diagnostic> Diagnostics { get; }
    public double? LoraWeight { get; }
    public string? TriggerPhrase => GetString(MetadataKeys.TriggerPhrase);

    private ModelSpecDocument(Dictionary<string, JsonElement> fields)
    {
        this.fields = fields;
        List<Diagnostic> diagnostics = [];
        Prompt = PromptFacts.Read(this, diagnostics);
        if (fields.TryGetValue(MetadataKeys.LoraDefaultWeight, out JsonElement weight))
        {
            if (weight.ValueKind != JsonValueKind.String)
                diagnostics.Add(new(MetadataKeys.LoraDefaultWeight, Problem.ExpectedString));
            else if (weight.GetString() is string text && !text.Contains('\0') && double.TryParse(text, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double number) && double.IsFinite(number))
                LoraWeight = number;
            else
                diagnostics.Add(new(MetadataKeys.LoraDefaultWeight, Problem.InvalidWeight));
        }
        Diagnostics = diagnostics.AsReadOnly();
    }

    public static ModelSpecDocument Parse(string json)
    {
        using JsonDocument document = JsonDocument.Parse(json);
        return FromElement(document.RootElement);
    }

    internal static ModelSpecDocument FromElement(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object)
            throw new JsonException("Expected a metadata object.");
        Dictionary<string, JsonElement> values = new(StringComparer.Ordinal);
        foreach (JsonProperty property in root.EnumerateObject())
        {
            if (!values.TryAdd(property.Name, property.Value.Clone()))
                throw new JsonException("Duplicate top-level metadata key.");
        }
        return new(values);
    }

    public static ModelSpecDocument FromHeader(IEnumerable<KeyValuePair<string, string>> metadata)
    {
        Dictionary<string, JsonElement> values = new(StringComparer.Ordinal);
        foreach ((string key, string value) in metadata)
        {
            ArgumentNullException.ThrowIfNull(value);
            values.Add(key, JsonSerializer.SerializeToElement(value));
        }
        return new(values);
    }

    public string ToJson() => JsonSerializer.Serialize(fields);

    internal void WriteTo(Utf8JsonWriter writer)
    {
        writer.WriteStartObject();
        foreach ((string key, JsonElement value) in fields)
        {
            writer.WritePropertyName(key);
            value.WriteTo(writer);
        }
        writer.WriteEndObject();
    }

    public bool Contains(string key) => fields.ContainsKey(key);

    public string? GetString(string key) => fields.TryGetValue(key, out JsonElement value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    /// <summary>Reject a non-string sidecar value instead of silently dropping it from the header.</summary>
    public bool TryGetHeader(out IReadOnlyDictionary<string, string>? metadata)
    {
        metadata = null;
        if (fields.Values.Any(value => value.ValueKind != JsonValueKind.String))
            return false;
        metadata = fields.ToFrozenDictionary(pair => pair.Key, pair => pair.Value.GetString()!, StringComparer.Ordinal);
        return true;
    }

    /// <summary>Null removes a field. An invalid edit rejects the whole patch. Existing diagnostics on untouched keys do not block unrelated edits.</summary>
    public EditResult Patch(IReadOnlyDictionary<string, string?> edits)
    {
        Dictionary<string, JsonElement> next = new(fields, StringComparer.Ordinal);
        HashSet<string> changed = new(StringComparer.Ordinal);
        foreach ((string key, string? value) in edits)
        {
            if (string.IsNullOrWhiteSpace(key) || key.Any(char.IsControl) || !changed.Add(key))
                return new(null, Array.AsReadOnly(new[] { new Diagnostic(key, Problem.InvalidKey) }));
            if (value is null)
                next.Remove(key);
            else
                next[key] = JsonSerializer.SerializeToElement(value);
        }
        ModelSpecDocument candidate = new(next);
        Diagnostic[] errors = candidate.Diagnostics.Where(issue => changed.Contains(issue.Key)).ToArray();
        return new(errors.Length == 0 ? candidate : null, Array.AsReadOnly(errors));
    }
}
