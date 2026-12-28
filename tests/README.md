# Compatibility checks

Use the .NET 10 SDK with .NET 8 and 10 runtimes and Python 3.10 or later.

```sh
python tools/generate.py --check
python tests/verify.py
python tests/schema.py
dotnet restore
dotnet format --no-restore --verify-no-changes
dotnet build -c Release --no-restore
dotnet run --project tests/Conformance -c Release --no-build -f net8.0
dotnet run --project tests/Conformance -c Release --no-build -f net10.0
dotnet pack --no-build -c Release -o artifacts
python tests/packages.py
dotnet tool install Hartsy.ModelSpec.Cli --prerelease --source artifacts --tool-path ./artifacts/tool
python tests/cli.py ./artifacts/tool/hartsy-modelspec
```

Run in a clean checkout. On Windows append `.exe` to the tool path passed to Python. The independent Python check covers the portable patch vectors. Each vector supplies the original object, string replacements or null deletions, and the expected object. A null result means reject all changes. The .NET runner also exercises header conversion, typed facts, diagnostics, duplicate keys, length limits, geometry and digest scope. Fixtures are synthetic.

For downstream verification, install the resulting package from the local artifacts folder into an empty package cache. Feed it a consumer's flat string map, edit one field and reopen the header and sidecar in a separate reader. Compare every untouched value, including unrecognized fields. Verify the consumer can still read the original artifact after removing the candidate. Do not publish during this check.
