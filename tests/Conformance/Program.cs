using System.Text.Json;
using System.Text.Json.Nodes;
using Hartsy.ModelSpec;
using Hartsy.ModelSpec.NewtonsoftJson;
using Newtonsoft.Json.Linq;
using JsonNet = Newtonsoft.Json.JsonConvert;

static void Check(bool condition, string label)
{
    if (!condition)
        throw new InvalidOperationException(label);
}

JsonSerializerOptions options = new() { Converters = { new ModelSpecJsonConverter() } };
Newtonsoft.Json.JsonSerializerSettings settings = new() { Converters = { new ModelSpecNewtonsoftConverter() } };
using JsonDocument vectors = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "vectors.json")));
foreach (JsonElement vector in vectors.RootElement.EnumerateArray())
{
    string label = vector.GetProperty("id").GetString()!;
    string input = vector.GetProperty("input").GetRawText();
    ModelSpecDocument source = ModelSpecDocument.Parse(input);
    EditResult edit = source.Patch(vector.GetProperty("edit").Deserialize<Dictionary<string, string?>>()!);
    JsonNode? output = edit.Document is null ? null : JsonNode.Parse(edit.Document.ToJson());
    Check(JsonNode.DeepEquals(output, JsonNode.Parse(vector.GetProperty("expected").GetRawText())), label);
    Check(JsonNode.DeepEquals(JsonNode.Parse(input), JsonNode.Parse(source.ToJson())), label + " mutated source");
    Check(edit.Success == (edit.Errors.Count == 0), label + " diagnostics");
    ModelSpecDocument stj = JsonSerializer.Deserialize<ModelSpecDocument>(input, options)!;
    ModelSpecDocument jsonNet = JsonNet.DeserializeObject<ModelSpecDocument>(input, settings)!;
    Check(JsonNode.DeepEquals(JsonNode.Parse(input), JsonNode.Parse(JsonSerializer.Serialize(stj, options))), label + " System.Text.Json");
    Check(JsonNode.DeepEquals(JsonNode.Parse(input), JsonNode.Parse(JsonNet.SerializeObject(jsonNet, settings))), label + " Newtonsoft.Json");
}

string isoDate = "2026-01-02T03:04:05.000+04:00";
string row = """{"Metadata":{"modelspec.date":"2026-01-02T03:04:05.000+04:00","modelspec.trigger_phrase":"<tag>"},"Date":"2026-01-02T03:04:05Z"}""";
Envelope envelope = JsonNet.DeserializeObject<Envelope>(row, settings)!;
Check(envelope.Metadata!.GetString(MetadataKeys.Date) == isoDate && envelope.Date is DateTime, "date scope");
JObject token = JObject.FromObject(envelope, Newtonsoft.Json.JsonSerializer.Create(settings));
Check(token["Metadata"] is JObject && (string?)token["Metadata"]![MetadataKeys.Date] == isoDate, "nested token");
Check(JsonSerializer.Serialize(envelope, options).Contains(@"\u003Ctag\u003E", StringComparison.OrdinalIgnoreCase), "writer escaping");
Check(JsonNet.DeserializeObject<Envelope>("""{"Metadata":null}""", settings)!.Metadata is null, "null metadata");
foreach (string bad in new[] { """{"field":1.234567890123456789}""", """{"a":1,"a":2}""", "[]" })
{
    try
    {
        JsonNet.DeserializeObject<ModelSpecDocument>(bad, settings);
        throw new InvalidOperationException("lossy conversion accepted");
    }
    catch (Newtonsoft.Json.JsonException) { }
}

ModelSpecDocument facts = ModelSpecDocument.FromHeader(new Dictionary<string, string>
{
    [MetadataKeys.PromptFormat] = " Json ",
    [MetadataKeys.NegativeMode] = "none",
    [MetadataKeys.PromptCapability] = "BOXES, boxes, future, text-rendering",
    [MetadataKeys.BoxOrder] = "yxyx-1000",
    [MetadataKeys.TextEncoder] = "",
    [MetadataKeys.LoraDefaultWeight] = "0.75",
    [MetadataKeys.TriggerPhrase] = "α, β"
});
Check(facts.Prompt.Format == PromptFormat.Json && facts.Prompt.Negative == NegativeMode.None, "typed scalar");
Check(facts.Prompt.Supports!.SequenceEqual([PromptCapability.Boxes, PromptCapability.TextRendering]), "stable list");
Check(facts.Prompt.Boxes == new BoxGeometry(BoxOrder.Yxyx, 1000), "geometry");
Check(facts.Prompt.Encoders?.Count == 0 && ModelSpecDocument.Parse("{}").Prompt.Encoders is null, "absence");
Check(facts.LoraWeight == 0.75 && facts.TriggerPhrase == "α, β", "LoRA");
Check(facts.Diagnostics.Single() == new Diagnostic(MetadataKeys.PromptCapability, Problem.UnknownValue), "unknown member");
Check(facts.TryGetHeader(out IReadOnlyDictionary<string, string>? header) && header![MetadataKeys.PromptFormat] == " Json ", "raw strings");
ModelSpecDocument mixed = ModelSpecDocument.Parse("""{"modelspec.prompt_format":1,"nested":[null]}""");
Check(!mixed.TryGetHeader(out _) && mixed.Diagnostics.Single().Problem == Problem.ExpectedString, "non-string header");
foreach (string invalid in new[] { "NaN", "Infinity", "1e1000", "0,5", "1\0" })
    Check(!facts.Patch(new Dictionary<string, string?> { [MetadataKeys.LoraDefaultWeight] = invalid }).Success, invalid);
foreach (string invalid in new[] { "xyxy-2147483648", "abcd-1", "yxyx--1", "xyxy-1.5", "xyxy-1\0" })
    Check(!facts.Patch(new Dictionary<string, string?> { [MetadataKeys.BoxOrder] = invalid }).Success, invalid);
foreach (int length in new[] { 200, 201 })
{
    string value = "clip".PadRight(length - 3, ',') + "vlm";
    Check(facts.Patch(new Dictionary<string, string?> { [MetadataKeys.TextEncoder] = value }).Success == (length == 200), "length");
}
try
{
    ModelSpecDocument.Parse("""{"a":1,"a":2}""");
    throw new InvalidOperationException("duplicate accepted");
}
catch (JsonException) { }

using MemoryStream file = new([1, 2, 3]);
using MemoryStream payload = new([3]);
FileDigest whole = await FileDigest.ComputeAsync(file);
TensorDigest tensor = await TensorDigest.ComputeAsync(payload);
Check(whole.Hex.Length == 64 && tensor.WireValue.StartsWith("0x", StringComparison.Ordinal) && whole.Hex != tensor.WireValue[2..], "scope");
Console.WriteLine("Conformance passed.");

internal sealed record Envelope(ModelSpecDocument? Metadata, object? Date);
