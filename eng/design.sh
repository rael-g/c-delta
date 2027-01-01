#!/usr/bin/env bash
# Lists what the documents design and the code does not build yet, grouped by milestone of the
# roadmap, and fails when an item belongs to a milestone that is already accepted.
# docs/compiler/engineering.md#design-against-the-code
set -euo pipefail

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$root"

# The milestone in progress: every milestone before it in the roadmap is accepted.
current="M9"

python3 -I - "$current" <<'PY'
import glob
import os
import re
import sys

CURRENT = sys.argv[1]
DOCS = "docs"
ORDER = ["M0", "M1", "M2", "M3", "MVP", "M4", "M5", "M6", "M7", "M8", "M9", "M10", "M11", "M12", "Later"]


def read(path):
    with open(path, encoding="utf-8") as handle:
        return handle.read()


def files(patterns, excluded=("/obj/", "/bin/", "/artifacts/")):
    found = []
    for pattern in patterns:
        for path in glob.glob(pattern, recursive=True):
            if os.path.isfile(path) and not any(part in "/" + path for part in excluded):
                found.append(path)
    return sorted(found)


def slug(heading):
    text = heading.strip().lower().replace("`", "")
    text = re.sub(r"[^\w\- ]", "", text)
    return text.replace(" ", "-")


# ---------------------------------------------------------------- the roadmap

sections = {}
current_section = None
for line in read(f"{DOCS}/roadmap.md").splitlines():
    heading = re.match(r"## (M\d+|MVP|Later)\b", line)
    if heading:
        current_section = heading.group(1)
        sections.setdefault(current_section, [])
        continue
    if re.match(r"## ", line):
        current_section = "M12" if line.startswith("## M12") else None
        if current_section:
            sections.setdefault(current_section, [])
        continue
    if current_section:
        sections[current_section].append(line)
sections = {name: "\n".join(lines) for name, lines in sections.items()}

links = []
for name, text in sections.items():
    for target in re.findall(r"\]\(([^)#]*)(?:#([^)]*))?\)", text):
        links.append((name, os.path.normpath(os.path.join(DOCS, target[0])) if target[0] else None, target[1]))


def earliest(names):
    names = list(names)
    return min(names, key=ORDER.index) if names else None


def milestone(file, anchors, keys, via=()):
    """The milestone of the roadmap an item belongs to: the first section that names the item, then
    the one that links the document section the item is described in."""
    for key in keys[:1]:
        pattern = re.compile(r"(?<![\w.])" + re.escape(key) + r"(?![\w])")
        found = [name for name, text in sections.items() if pattern.search(text)]
        if found:
            return earliest(found)
    for target, anchor in via:
        found = [name for name, linked, target_anchor in links if linked == target and target_anchor == anchor]
        if found:
            return earliest(found)
    for key in keys[1:]:
        pattern = re.compile(r"(?<![\w.])" + re.escape(key) + r"(?![\w])")
        found = [name for name, text in sections.items() if pattern.search(text)]
        if found:
            return earliest(found)
    for anchor in anchors:
        found = [name for name, linked, target in links if linked == file and target == anchor]
        if found:
            return earliest(found)
    found = [name for name, linked, target in links if linked == file and not target]
    if found:
        return earliest(found)
    found = [name for name, linked, _ in links if linked == file]
    return earliest(found) or "unplaced"


def anchors_of(path, line_number):
    """The anchors of the headings above a line, innermost first."""
    chain = []
    levels = []
    for number, line in enumerate(read(path).splitlines(), 1):
        if number > line_number:
            break
        heading = re.match(r"(#+) (.*)", line)
        if heading:
            level = len(heading.group(1))
            while levels and levels[-1][0] >= level:
                levels.pop()
            levels.append((level, slug(heading.group(2))))
    return [anchor for _, anchor in reversed(levels)]


# ---------------------------------------------------------------- the code

def read_text(path):
    try:
        return read(path)
    except UnicodeDecodeError:
        return ""


tests_text = "\n".join(
    read_text(path) for path in files(["tests/**/*", "lib/std/**/*.csz", "lib/corelib/**/*.csz", "packages/**/*.csz"])
)
src_text = "\n".join(read(path) for path in files(["src/**/*.cs"]))
cli_text = "\n".join(read(path) for path in files(["src/CDelta.Cli/*.cs"]))
public_api = [line for path in ("lib/std/PublicApi.txt", "lib/corelib/PublicApi.txt") for line in read(path).splitlines()]

missing = []  # (milestone, kind, what, where)


def report(file, line_number, kind, what, keys=(), via=()):
    anchors = anchors_of(file, line_number)
    missing.append((milestone(file, anchors, keys, via), kind, what, f"{file}:{line_number}"))


def row_link(file, cell):
    """The document section a table row links to."""
    target = re.search(r"\]\(([^)#]*)(?:#([^)]*))?\)", cell)
    if not target:
        return []
    return [(os.path.normpath(os.path.join(os.path.dirname(file), target.group(1))) if target.group(1) else file, target.group(2) or "")]


def table_rows(path, header_prefix=None):
    """Rows of the tables of a document with their line numbers."""
    for number, line in enumerate(read(path).splitlines(), 1):
        if line.startswith("|") and not re.match(r"\|[-| ]+\|$", line):
            cells = [cell.strip() for cell in line.strip().strip("|").split("|")]
            yield number, cells


# ---- every diagnostic is reported by a case of the tests

test_codes = set(re.findall(r"CD\d{4}", tests_text))
for number, cells in table_rows(f"{DOCS}/compiler/diagnostics.md"):
    code = re.fullmatch(r"CD\d{4}", cells[0])
    if code and cells[0] not in test_codes and not cells[1].startswith("retired"):
        if "compiler bug" in cells[1]:
            continue
        report(f"{DOCS}/compiler/diagnostics.md", number, "diagnostic without a case", cells[0], [cells[0], cells[0][:3] + cells[0][3] + "xxx"], row_link(f"{DOCS}/compiler/diagnostics.md", cells[-1]))

# ---- the commands of cdc

for number, cells in table_rows(f"{DOCS}/compiler/driver-toolchain-sdk.md"):
    command = re.match(r"`cdc ([a-z]+)", cells[0])
    if command and not re.search(rf'"{command.group(1)}"', cli_text):
        report(f"{DOCS}/compiler/driver-toolchain-sdk.md", number, "command not accepted", "cdc " + command.group(1), ["cdc " + command.group(1), "`" + command.group(1) + "`"])

# ---- the attributes the compiler reads

attribute_classes = set()
for path in files(["lib/corelib/**/*.csz"]):
    attribute_classes.update(re.findall(r"class (\w+)Attribute\b", read(path)))
for number, cells in table_rows(f"{DOCS}/language/intrinsics-attributes.md"):
    attribute = re.match(r"`\[(\w+)", cells[0])
    if attribute and cells[0].startswith("`[") and len(cells) > 3:
        name = attribute.group(1)
        read_by_compiler = re.search(rf'(?<!\w){name}(Attribute)?(?!\w)', src_text) is not None or "as in C#" in cells[2]
        if name not in attribute_classes or not read_by_compiler:
            report(f"{DOCS}/language/intrinsics-attributes.md", number, "attribute not built or not read", name, ["[" + name], row_link(f"{DOCS}/language/intrinsics-attributes.md", cells[-1]))

# ---- the annotations of the IR and the options of a projection

for number, cells in table_rows(f"{DOCS}/compiler/ir.md"):
    annotation = re.match(r"`ann\.(\w+)", cells[0])
    if annotation and len(cells) > 3 and f'"{annotation.group(1)}"' not in src_text and f"ann.{annotation.group(1)}" not in src_text:
        report(f"{DOCS}/compiler/ir.md", number, "annotation not read", "ann." + annotation.group(1), ["ann." + annotation.group(1)])
parser = read("src/CDelta.Projection/ProjectionOptionsParser.cs")
for number, cells in table_rows(f"{DOCS}/language/c-interop.md"):
    option = re.match(r"`(\w+) ", cells[0])
    if option and cells[0].endswith("`") and len(cells) == 3 and cells[2] and f'"{option.group(1)}"' not in parser and cells[1] and "key" in cells[0] or (option and option.group(1) in ("prefix", "case") and f'"{option.group(1)}"' not in parser):
        report(f"{DOCS}/language/c-interop.md", number, "projection option not parsed", option.group(1), [])

# ---- the signatures of the std and of the corelib

api_members = set()
type_names = set()


def without_generics(text):
    previous = None
    while previous != text:
        previous = text
        text = re.sub(r"<[^<>]*>", "", text)
    return text


for line in public_api:
    declaration = without_generics(re.sub(r" = -?\d+$", "", line))
    declaration = re.sub(r"\.extension\([^)]*\)", "", declaration)
    conversion = re.search(r"(\w+)\.(?:implicit|explicit) operator (?:checked )?(?:[\w.]*\.)?(\w+)\(", declaration)
    if conversion:
        api_members.add(f"{conversion.group(1)}.{conversion.group(2)}")
    named = re.search(r"([\w.]+)\([^()]*\)\s*(?:where .*)?$", declaration)
    declaration = named.group(1) if named else declaration.split(" ")[-1]
    parts = declaration.split(".")
    api_members.add(".".join(parts[-2:]))
    type_names.update(parts)


EXAMPLE_SECTION = "## Formatting"


def check_signatures(path):
    lines = read(path).splitlines()
    inside = False
    stack = []  # (name, depth)
    depth = 0
    surface = False
    for number, line in enumerate(lines, 1):
        if line.startswith("#"):
            surface = line != EXAMPLE_SECTION
        if line.startswith("```"):
            inside = line.startswith("```csharp") and surface if not inside else False
            stack, depth = [], 0
            continue
        if not inside:
            continue
        text = line.strip()
        declared = re.match(r"(?:public |internal )?(?:static |abstract |sealed |readonly |unsafe |partial |ref )*(?:struct|class|interface|enum|record)\s+(\w+)", text)
        if declared and not text.startswith("//"):
            name = declared.group(1)
            if name not in type_names:
                report(path, number, "std type not built", name, [name])
            stack.append((name, depth))
            depth += text.count("{") - text.count("}")
            if "{ }" in text or text.endswith("}"):
                stack.pop()
            continue
        member = re.match(r"(?:public |static |abstract |readonly |unsafe |extern )*(?:[\w<>\[\],.?* ()]+?)\s+(\w+)\s*(?:<[^>(]*>)?\(", text)
        if stack and member and not text.startswith(("//", "return", "where", "[")):
            owner = stack[-1][0]
            name = member.group(1)
            if f"{owner}.{name}" not in api_members and not (name == owner and any(m.startswith(owner + ".") for m in api_members)):
                report(path, number, "std member not built", f"{owner}.{name}", [owner + "." + name, owner])
        else:
            enum_member = re.match(r"public enum (\w+) \{ (.*) \}", text)
            if enum_member:
                for value in re.findall(r"(\w+)(?: = \d+)?", enum_member.group(2)):
                    if f"{enum_member.group(1)}.{value}" not in api_members:
                        report(path, number, "std member not built", f"{enum_member.group(1)}.{value}", [enum_member.group(1)])
        depth += text.count("{") - text.count("}")
        while stack and depth <= stack[-1][1]:
            stack.pop()


check_signatures(f"{DOCS}/std.md")

# ---- the normative tables of behaviour are traced to tests

traced = tests_text + "\n" + "\n".join(read(path) for path in files(["lib/std/**/*.csz"]))
for number, cells in table_rows(f"{DOCS}/language/memory.md"):
    for message in re.findall(r'panic "([^"]+)"', cells[-1] if cells else ""):
        if message not in traced:
            report(f"{DOCS}/language/memory.md", number, "panic message without a test", message, [message])
for number, cells in table_rows(f"{DOCS}/std.md"):
    for message in re.findall(r"panics with `([^`]+)`", cells[-1] if cells else ""):
        if message not in traced:
            report(f"{DOCS}/std.md", number, "panic message without a test", message, [message])

# ---------------------------------------------------------------- the listing

accepted = ORDER[: ORDER.index(CURRENT)]
failed = False
by_milestone = {}
for entry in missing:
    by_milestone.setdefault(entry[0], []).append(entry)
for name in ORDER + ["unplaced"]:
    entries = sorted(set(by_milestone.get(name, [])))
    if not entries:
        continue
    flag = " (accepted)" if name in accepted else ""
    print(f"{name}{flag}: {len(entries)}")
    for _, kind, what, where in entries:
        print(f"  {kind}: {what} ({where})")
    if name in accepted or name == "unplaced":
        failed = True
if failed:
    print("design.sh: the documents design what an accepted milestone does not build", file=sys.stderr)
    sys.exit(1)
PY
