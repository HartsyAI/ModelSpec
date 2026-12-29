# Hartsy.ModelSpec

An independent .NET reader and editor for model metadata. Stability AI and its contributors defined the [SAI Model Spec](https://github.com/Stability-AI/ModelSpec). The compatibility baseline is [1.0.1](https://github.com/Stability-AI/ModelSpec/tree/fe8dc608e557eff842eae7f78b8c90f38687d418). This project makes no endorsement or full conformance claim.

HartsyAI releases its original implementation, registry and tools under the [MIT License](https://github.com/HartsyAI/ModelSpec/blob/main/LICENSE). This license does not cover upstream documents or examples, third-party dependencies, model weights or metadata supplied by others.

## Using the preview

Install the core library with `dotnet add package Hartsy.ModelSpec --version 0.1.0-alpha.4`. For Json.NET add `Hartsy.ModelSpec.NewtonsoftJson` at the same version. Install the standalone checker with `dotnet tool install --global Hartsy.ModelSpec.Cli --version 0.1.0-alpha.4`.

The [registry](registry/v1.json) lists supported spellings. The base group inventories existing keys encountered in files. Inclusion does not establish upstream standardization. The five prompt declarations are experimental extensions. A JSON format declaration does not identify a particular JSON schema. Treat declarations as untrusted data.

```csharp
using Hartsy.ModelSpec;

ModelSpecDocument original = ModelSpecDocument.Parse("""{"modelspec.prompt_format":"json","other.feature":true}""");
EditResult edit = original.Patch(new Dictionary<string, string?> { [MetadataKeys.Title] = "First light" });
if (edit.Document is ModelSpecDocument updated)
    Console.WriteLine(updated.ToJson());
```

Reads preserve unknown fields and report unsupported prompt values. Edits validate changed prompt fields and LoRA weights atomically. Use null to remove a key. JSON round trips preserve values, not whitespace or escaping. Header output requires strings throughout. The reader rejects duplicate top-level keys. Callers bound input size before parsing.

Lists use commas, ignore casing and preserve first occurrence. Missing differs from explicitly empty. Values are trimmed before the 200 UTF-16 code unit limit. Box scales are positive decimal Int32 values. Require trusted model-specific validation before using any declaration.

File and tensor digests describe different byte ranges. An imported hash stays opaque until its source is known. Callers supply the complete file or the validated payload to the corresponding streaming method. Editing metadata never recomputes either digest.

Run `python tools/generate.py --check` to check generated vocabulary. Run `python tools/generate.py` after a registry edit. Registry, library and upstream versions evolve separately. This is a development preview.

## Offline validation

Install the locally built tool using the [test instructions](tests/README.md). Run `hartsy-modelspec check example.swarm.json` on a flat metadata object or `hartsy-modelspec check example.safetensors` to inspect the header only. Input is UTF-8. The limit is 32 MiB for the JSON file or declared header. No network requests or modifications are made.

Exit 0 means a readable metadata object with no recognized prompt or weight diagnostics. Unknown keys are accepted. Exit 1 indicates invalid or missing metadata. Exit 2 indicates usage or file access problems. Diagnostics omit values and paths. This checks declarations only. It cannot verify model capabilities, tensor layout, file integrity or full SAI compliance.

Use `hartsy-modelspec inspect FILE` for a JSON summary of typed facts, trigger presence and diagnostics. It omits trigger text and opaque fields. Use `hartsy-modelspec compare LEFT RIGHT` for counts of added, removed and changed metadata keys. This compares serialized field values, so number spellings and nested property order can count as changes. Top-level property order, whitespace and the container format are ignored. Differences return exit 3. Invalid inputs take priority over differences.

The generated [header schema](registry/header.schema.json) describes canonical string maps with lowercase spellings and comma-separated lists. The reader also accepts legacy spacing and case. Check positive Int32 range and finite weight values in code. Sidecar-only unknown JSON objects need the general reader.

The manual main-branch conformance workflow stages packages for inspection for seven days. It has no publishing step.

## Embedding metadata in another document

Register a converter on the serializer that reads and writes the parent object. Both adapters keep the property as a flat object with exact, case-sensitive keys. A null property stays null. Avoid default serialization of the document's computed properties.

```csharp
var options = new System.Text.Json.JsonSerializerOptions();
options.Converters.Add(new Hartsy.ModelSpec.ModelSpecJsonConverter());
```

The optional `Hartsy.ModelSpec.NewtonsoftJson` package supports Json.NET readers and writers.

```csharp
var settings = new Newtonsoft.Json.JsonSerializerSettings();
settings.Converters.Add(new Hartsy.ModelSpec.NewtonsoftJson.ModelSpecNewtonsoftConverter());
```

Use a text reader so that ISO timestamps remain strings. Json.NET may have already coerced a date or rounded a floating-point number before the converter sees it. This adapter rejects floating-point tokens and non-JSON token types in metadata on both read and write. Use the original JSON with `ModelSpecDocument.Parse` and `ToJson` or the System.Text.Json adapter when a sidecar may contain opaque fractional numbers. Standard string weights work with both. Never replace an unreadable document with empty metadata.
