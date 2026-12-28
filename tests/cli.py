"""Run the installed tool on newly generated data. Pass the executable path as argument one."""
import json
from pathlib import Path
import struct
import subprocess
import sys
import tempfile


def check(path, code, expected):
    result = subprocess.run([sys.argv[1], "check", str(path)], capture_output=True, timeout=15)
    output = result.stdout + result.stderr
    if result.returncode != code or expected not in output or b"private-marker" in output:
        raise RuntimeError((path.name, result.returncode, output))


with tempfile.TemporaryDirectory() as folder:
    root = Path(folder)
    side = root / "private-marker.json"
    check(side, 2, b"FileUnavailable")
    side.write_text('{"modelspec.prompt_format":"json","future":[1,true]}', encoding="utf8")
    check(side, 0, b"OK")
    side.write_bytes(b'{"modelspec.prompt_format":"private-marker"}')
    check(side, 1, b"UnknownValue")
    side.write_bytes(b'{"x":1,"x":2}')
    check(side, 1, b"InvalidJson")
    side.write_bytes(b'{"x":"\xff"}')
    check(side, 1, b"InvalidUtf8")
    model = root / "sample.safetensors"
    data = {"__metadata__": {"modelspec.prompt_boxes": "xyxy-1"}, "w": {"dtype": "U8", "shape": [1], "data_offsets": [0, 1]}}
    header = json.dumps(data).encode()
    header += b" " * (-len(header) % 8)
    model.write_bytes(struct.pack("<Q", len(header)) + header + b"\xff")
    check(model, 0, b"OK")
    side.write_text(json.dumps(data["__metadata__"]), encoding="utf8")
    def report(code, *args):
        process = subprocess.run([sys.argv[1], *args], capture_output=True, timeout=15)
        if process.returncode != code or b"private-marker" in process.stdout + process.stderr:
            raise RuntimeError("unexpected report status or disclosure")
        return json.loads(process.stdout)

    if report(0, "compare", side, model) != {"added": 0, "removed": 0, "changed": 0}:
        raise ValueError("cross-container comparison")
    side.write_text('{"modelspec.prompt_boxes":"xyxy-2","private-marker":"private-marker"}', encoding="utf8")
    if report(3, "compare", model, side) != {"added": 1, "removed": 0, "changed": 1}:
        raise ValueError("changed metadata")
    if report(0, "inspect", side)["scale"] != 2:
        raise ValueError("geometry not reported")
    if report(2, "inspect", root / "missing") != {"error": "FileUnavailable"}:
        raise ValueError("missing file")
    for raw, message in [(b'{}', b"MissingMetadata"), (b'{"__metadata__":{"x":1}}', b"ExpectedStringMap"),
                         (b'{"__metadata__":{},"__metadata__":{}}', b"DuplicateMetadata")]:
        model.write_bytes(struct.pack("<Q", len(raw)) + raw)
        check(model, 1, message)
    model.write_bytes(struct.pack("<Q", 12) + b"{}")
    check(model, 1, b"TruncatedMetadata")
    if report(1, "compare", side, model) != {"error": "TruncatedMetadata"}:
        raise ValueError("invalid comparison")
    model.write_bytes(struct.pack("<Q", 2**64 - 1))
    check(model, 1, b"InvalidMetadataLength")
print("Installed CLI checks passed.")
