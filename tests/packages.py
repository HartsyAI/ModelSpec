"""Check package contents without loading assemblies or printing build paths."""
from pathlib import Path
from xml.etree import ElementTree
from zipfile import ZipFile

root = Path(__file__).resolve().parents[1]
packages = list((root / "artifacts").glob("*.nupkg"))
if len(packages) != 3:
    raise ValueError("expected three packages in a clean artifacts folder")

paths = {str(root), root.as_posix(), str(Path.home()), Path.home().as_posix()}
markers = {s.encode(encoding) for s in paths for encoding in ("utf-8", "utf-16-le")}
found_schema = False
for package in packages:
    with ZipFile(package) as archive:
        if archive.read("LICENSE") != (root / "LICENSE").read_bytes():
            raise ValueError("incorrect license file")
        manifest, = [name for name in archive.namelist() if name.endswith(".nuspec")]
        metadata = ElementTree.fromstring(archive.read(manifest))
        license_node = metadata.find(".//{*}license")
        if license_node is None or license_node.get("type") != "expression" or license_node.text != "MIT":
            raise ValueError("incorrect license expression")
        for entry in archive.namelist():
            data = archive.read(entry)
            if any(marker in data for marker in markers):
                raise ValueError(f"local path in {entry}")
            if entry.endswith((".cs", ".env", ".pdb")):
                raise ValueError("unexpected source, symbols or environment file")
            if entry == "registry/header.schema.json":
                if data != (root / entry).read_bytes():
                    raise ValueError("schema drift")
                found_schema = True
if not found_schema:
    raise ValueError("missing schema")
print("Package checks passed.")
