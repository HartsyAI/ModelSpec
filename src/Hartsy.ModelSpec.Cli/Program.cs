using System.Buffers.Binary;
using System.Text;
using System.Text.Json;
using Hartsy.ModelSpec;

const int limit = 32 * 1024 * 1024;
if (args is not ["check", string path])
{
    Console.Error.WriteLine("Usage: hartsy-modelspec check <sidecar.json|model.safetensors>");
    return 2;
}

static int Fail(string code, int status = 1)
{
    Console.Error.WriteLine(code);
    return status;
}

try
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
        return Fail("InvalidMetadataLength");
    byte[] bytes = new byte[(int)length];
    input.ReadExactly(bytes);
    string json = new UTF8Encoding(false, true).GetString(bytes);
    if (tensor)
    {
        using JsonDocument header = JsonDocument.Parse(json);
        if (header.RootElement.ValueKind != JsonValueKind.Object)
            return Fail("ExpectedHeader");
        JsonElement? metadata = null;
        foreach (JsonProperty entry in header.RootElement.EnumerateObject())
        {
            if (!entry.NameEquals("__metadata__"))
                continue;
            if (metadata.HasValue)
                return Fail("DuplicateMetadata");
            metadata = entry.Value;
        }
        if (!metadata.HasValue)
            return Fail("MissingMetadata");
        json = metadata.Value.GetRawText();
    }
    ModelSpecDocument document = ModelSpecDocument.Parse(json);
    foreach (Diagnostic issue in document.Diagnostics)
        Console.Error.WriteLine($"{issue.Key} {issue.Problem}");
    if (tensor && !document.TryGetHeader(out _))
        return Fail("ExpectedStringMap");
    if (document.Diagnostics.Count != 0)
        return 1;
    Console.WriteLine("OK");
    return 0;
}
catch (EndOfStreamException) { return Fail("TruncatedMetadata"); }
catch (DecoderFallbackException) { return Fail("InvalidUtf8"); }
catch (JsonException) { return Fail("InvalidJson"); }
catch (InvalidOperationException) { return Fail("InvalidMetadata"); }
catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
{
    return Fail("FileUnavailable", 2);
}
