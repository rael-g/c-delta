#!/usr/bin/env bash
set -euo pipefail

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$root"

eng/adr.sh

out="artifacts/reference"
work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT

source_extension=.csz
reader_extension=.cs

read_library() {
    local library="$1" output="$2" stage="$work/stage"
    while IFS= read -r -d '' file; do
        mkdir -p "$stage/$(dirname "$file")"
        cp "$file" "$stage/${file%"$source_extension"}$reader_extension"
    done < <(find "$library" -type f -name "*$source_extension" -print0)
    (cd "$stage" && docir read "$library" -o "$output")
    python3 -I - "$output" "$reader_extension" "$source_extension" <<'PY'
import json
import sys

path, reader, source = sys.argv[1:]
with open(path, encoding="utf-8") as handle:
    document = json.load(handle)


def restore(symbol):
    for location in symbol["locations"]:
        if location["file"].endswith(reader):
            location["file"] = location["file"][: -len(reader)] + source
    for member in symbol["members"]:
        restore(member)


for symbol in document["symbols"]:
    restore(symbol)
if "files" in document:
    document["files"] = [
        entry if not isinstance(entry, str) or not entry.endswith(reader) else entry[: -len(reader)] + source
        for entry in document["files"]
    ]
with open(path, "w", encoding="utf-8") as handle:
    json.dump(document, handle, ensure_ascii=False, indent=2)
PY
}

read_library lib/corelib "$work/corelib.json"
read_library lib/std "$work/std.json"
docir read src -o "$work/src.json"

docir link "$work/corelib.json" "$work/std.json" "$work/src.json" --strict -o "$work/linked.json"

python3 -I - "$work/corelib.json" "$work/std.json" <<'PY'
import json
import sys

undocumented = []


def visit(symbol, reachable):
    reachable = reachable and symbol["visibility"] == "public"
    if reachable and symbol["kind"] not in ("module", "namespace") and not symbol["doc"]["blocks"]:
        location = symbol["locations"][0]
        undocumented.append(f'{location["file"]}:{location["line"]}: {symbol["signature"]}')
    for member in symbol["members"]:
        visit(member, reachable)


for path in sys.argv[1:]:
    with open(path, encoding="utf-8") as document:
        for symbol in json.load(document)["symbols"]:
            visit(symbol, True)

if undocumented:
    print("\n".join(undocumented), file=sys.stderr)
    print(f"{len(undocumented)} public declarations have no doc comment", file=sys.stderr)
    sys.exit(1)
PY

rm -rf "$out"
mkdir -p "$(dirname "$out")"
docir write markdown "$work/linked.json" --pages --title "CDelta reference" -o "$out"
