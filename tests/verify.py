"""Independently check the portable edit vectors with the Python standard library."""
import json
from pathlib import Path
import re

root = Path(__file__).resolve().parents[1]
registry = json.loads((root / "registry/v1.json").read_text(encoding="utf-8"))
rules = {v["key"]: v for v in registry["prompt"].values()}


def valid(key, value):
    if key not in rules or value is None:
        return True
    rule = rules[key]
    text = value.strip().lower()
    if len(text.encode("utf-16-le")) // 2 > registry["maxPromptChars"]:
        return False
    allowed = set(rule["values"].values())
    if rule["kind"] == "list":
        return all(s.strip() in allowed for s in text.split(",") if s.strip())
    if rule["kind"] == "axes-positive-int32":
        axis, _, scale = text.partition("-")
        return axis in allowed and bool(re.fullmatch("[0-9]+", scale)) and 0 < int(scale) < 2**31
    return text in allowed


for case in json.loads((root / "tests/vectors.json").read_text(encoding="utf-8")):
    edits = case["edit"]
    result = None
    if all(valid(k, v) for k, v in edits.items()):
        result = case["input"] | edits
        for key, value in edits.items():
            if value is None:
                del result[key]
    if result != case["expected"]:
        raise ValueError(case["id"])
print("Portable vectors passed.")
