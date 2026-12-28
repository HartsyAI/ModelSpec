using System.Buffers.Binary;
using System.Text;
using System.Text.Json;
using Hartsy.ModelSpec;

const int limit = 32 * 1024 * 1024;
if (args is not (["check" or "inspect", _] or ["compare", _, _]))
{
    Console.Error.WriteLine("Usage: hartsy-modelspec check FILE | inspect FILE | compare LEFT RIGHT");
    return 2;
}

int Fail(string code, int status = 1)
{
    if (args[0] == "check")
        Console.Error.WriteLine(code);
    else
        Console.WriteLine(JsonSerializer.Serialize(new { error = code }));
    return status;
}

static ModelSpecDocument Read(string path)
{
    bool tensor = path.EndsWith(".safetensors", StringComparison.OrdinalIgnoreCase);
    using FileStream input = File.OpenRead(path);
    ulong length = (ulong)input.Length;
    if (tensor)
    {
        Span<byte> prefix = stackalloc byte[8];
        input.ReadExactly(prefix);
        length = BinaryPrimitives.ReadUInt64LittleEndian(prefix);
    }
    if (length == 0 || length > limit)
        throw new InvalidDataException("InvalidMetadataLength");
    byte[] bytes = new byte[(int)length];
    input.ReadExactly(bytes);
    string json = new UTF8Encoding(false, true).GetString(bytes);
    if (tensor)
    {
        using JsonDocument header = JsonDocument.Parse(json);
        if (header.RootElement.ValueKind != JsonValueKind.Object)
            throw new InvalidDataException("ExpectedHeader");
        JsonElement? metadata = null;
        foreach (JsonProperty entry in header.RootElement.EnumerateObject())
        {
            if (!entry.NameEquals("__metadata__"))
                continue;
            if (metadata.HasValue)
                throw new InvalidDataException("DuplicateMetadata");
            metadata = entry.Value;
        }
        if (!metadata.HasValue)
            throw new InvalidDataException("MissingMetadata");
        json = metadata.Value.GetRawText();
    }
    ModelSpecDocument document = ModelSpecDocument.Parse(json);
    if (tensor && !document.TryGetHeader(out _))
        throw new InvalidDataException("ExpectedStringMap");
    return document;
}

try
{
    ModelSpecDocument document = Read(args[1]);
    if (args[0] == "inspect")
    {
        PromptFacts prompt = document.Prompt;
        Console.WriteLine(JsonSerializer.Serialize(new
        {
            format = prompt.Format?.ToString(),
            negative = prompt.Negative?.ToString(),
            capabilities = prompt.Supports?.Select(item => item.ToString()),
            encoders = prompt.Encoders?.Select(item => item.ToString()),
            order = prompt.Boxes?.Order.ToString(),
            scale = prompt.Boxes?.Scale,
            triggerPresent = !string.IsNullOrWhiteSpace(document.TriggerPhrase),
            diagnostics = document.Diagnostics.Select(issue => new { key = issue.Key, problem = issue.Problem.ToString() })
        }));
        return document.Diagnostics.Count == 0 ? 0 : 1;
    }
    if (args[0] == "compare")
    {
        ModelSpecDocument other = Read(args[2]);
        if (document.Diagnostics.Count != 0 || other.Diagnostics.Count != 0)
            return Fail("InvalidDeclarations");
        using JsonDocument left = JsonDocument.Parse(document.ToJson());
        using JsonDocument right = JsonDocument.Parse(other.ToJson());
        Dictionary<string, JsonElement> remaining = right.RootElement.EnumerateObject().ToDictionary(p => p.Name, p => p.Value, StringComparer.Ordinal);
        int changed = 0;
        int removed = 0;
        foreach (JsonProperty field in left.RootElement.EnumerateObject())
        {
            if (!remaining.Remove(field.Name, out JsonElement value))
                removed++;
            else if (field.Value.GetRawText() != value.GetRawText())
                changed++;
        }
        Console.WriteLine(JsonSerializer.Serialize(new { added = remaining.Count, removed, changed }));
        return remaining.Count == 0 && removed == 0 && changed == 0 ? 0 : 3;
    }
    foreach (Diagnostic issue in document.Diagnostics)
        Console.Error.WriteLine($"{issue.Key} {issue.Problem}");
    if (document.Diagnostics.Count != 0)
        return 1;
    Console.WriteLine("OK");
    return 0;
}
catch (InvalidDataException ex) { return Fail(ex.Message); }
catch (EndOfStreamException) { return Fail("TruncatedMetadata"); }
catch (DecoderFallbackException) { return Fail("InvalidUtf8"); }
catch (JsonException) { return Fail("InvalidJson"); }
catch (InvalidOperationException) { return Fail("InvalidMetadata"); }
catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
{
    return Fail("FileUnavailable", 2);
}
