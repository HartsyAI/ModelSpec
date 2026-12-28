"""Check the generated canonical writer profile without a .NET dependency."""
import json
from pathlib import Path
import re

root = Path(__file__).resolve().parents[1]
schema = json.loads((root / "registry/header.schema.json").read_text(encoding="utf8"))
rules = schema["properties"]
registry = json.loads((root / "registry/v1.json").read_text(encoding="utf8"))
for definition in registry["prompt"].values():
    key = definition["key"]
    rule = rules[key]
    for value in definition["values"].values():
        if definition["kind"] == "axes-positive-int32":
            value += "-1000"
        if "enum" in rule:
            if value not in rule["enum"]:
                raise ValueError(key)
        elif not re.search(rule["pattern"], value):
            raise ValueError(key)

for key, good, bad in [
    ("modelspec.prompt_boxes", ["xyxy-1", "yxyx-1000"], ["xyxy-0", "yxyx-1\n", "xyz-2"]),
    ("modelspec.prompt_supports", ["boxes,text-rendering", ""], ["boxes,", "other"]),
    ("modelspec.prompt_encoder", ["t5,vlm", ""], ["llm, vlm", "future"]),
]:
    pattern = rules[key]["pattern"]
    if not all(re.search(pattern, text) for text in good) or any(re.search(pattern, text) for text in bad):
        raise ValueError(key)
print("Canonical schema checks passed.")
