using System.Globalization;
using static Hartsy.ModelSpec.Vocabulary;

namespace Hartsy.ModelSpec;

public sealed record BoxGeometry(BoxOrder Order, int Scale);

/// <summary>Null means undeclared or unreadable. An explicit empty list means no entries.</summary>
public sealed record PromptFacts(
    PromptFormat? Format,
    NegativeMode? Negative,
    IReadOnlyList<PromptCapability>? Supports,
    BoxGeometry? Boxes,
    IReadOnlyList<TextEncoder>? Encoders)
{
    internal static PromptFacts Read(ModelSpecDocument document, List<Diagnostic> diagnostics)
    {
        string? ReadValue(string key)
        {
            if (!document.Contains(key))
                return null;
            string? value = document.GetString(key)?.Trim();
            if (value is null)
                diagnostics.Add(new(key, Problem.ExpectedString));
            else if (value.Length > MetadataKeys.MaxPromptChars)
                diagnostics.Add(new(key, Problem.TooLong));
            else
                return value;
            return null;
        }

        T? Single<T>(string key, IReadOnlyDictionary<string, T> values) where T : struct, Enum
        {
            if (ReadValue(key) is not string value)
                return null;
            if (values.TryGetValue(value, out T result))
                return result;
            diagnostics.Add(new(key, Problem.UnknownValue));
            return null;
        }

        IReadOnlyList<T>? Many<T>(string key, IReadOnlyDictionary<string, T> values) where T : struct, Enum
        {
            if (ReadValue(key) is not string value)
                return null;
            List<T> result = [];
            bool unknown = false;
            foreach (string item in value.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
            {
                if (!values.TryGetValue(item, out T parsed))
                    unknown = true;
                else if (!result.Contains(parsed))
                    result.Add(parsed);
            }
            if (unknown)
                diagnostics.Add(new(key, Problem.UnknownValue));
            return result.AsReadOnly();
        }

        BoxGeometry? Geometry()
        {
            if (ReadValue(MetadataKeys.BoxOrder) is not string value)
                return null;
            int dash = value.IndexOf('-');
            if (dash > 0 && !value.Contains('\0') && BoxOrderValues.TryGetValue(value[..dash], out BoxOrder order)
                && int.TryParse(value.AsSpan(dash + 1), NumberStyles.None, CultureInfo.InvariantCulture, out int scale) && scale > 0)
                return new(order, scale);
            diagnostics.Add(new(MetadataKeys.BoxOrder, Problem.InvalidGeometry));
            return null;
        }

        return new(Single(MetadataKeys.PromptFormat, PromptFormatValues), Single(MetadataKeys.NegativeMode, NegativeModeValues),
            Many(MetadataKeys.PromptCapability, PromptCapabilityValues), Geometry(), Many(MetadataKeys.TextEncoder, TextEncoderValues));
    }
}
