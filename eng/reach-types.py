import re
import sys
import xml.etree.ElementTree as ElementTree
from pathlib import Path

MODIFIERS = {"public", "internal", "private", "protected", "static", "unsafe", "readonly", "ref",
             "sealed", "abstract", "partial", "extern", "new", "file"}
LITERAL = re.compile(
    r"^[ \t]*#[^\n]*|//[^\n]*|/\*.*?\*/|@\"(?:[^\"]|\"\")*\"|\$?\"(?:\\.|[^\"\\\n])*\""
    r"|'(?:\\.|[^'\\\n])*'",
    re.S | re.M,
)


BUILD_SYMBOLS = {"ARCH_X86_64", "OS_LINUX", "MODE_DEBUG", "DEBUG", "ABI_GNU", "LINK_LIBC"}
ACCESSORS = re.compile(r"\s*(?:(?:get|set|init|private|internal|public|protected)\s*;?\s*)+")


def condition_holds(expression):
    translated = re.sub(
        r"[A-Za-z_]\w*", lambda m: str(m.group(0) in BUILD_SYMBOLS), expression
    ).replace("&&", " and ").replace("||", " or ").replace("!", " not ")
    return bool(eval(translated, {"__builtins__": {}}, {"True": True, "False": False}))


def active_source(text):
    output = []
    frames = []
    active = True
    for line in text.split("\n"):
        directive = re.match(r"\s*#\s*(if|elif|else|endif)\b(.*)", line)
        if directive is None:
            output.append(line if active else "")
            continue
        kind, rest = directive.group(1), directive.group(2)
        if kind == "if":
            holds = active and condition_holds(rest)
            frames.append((active, holds))
            active = holds
        elif kind == "elif":
            outer, taken = frames[-1]
            holds = outer and not taken and condition_holds(rest)
            frames[-1] = (outer, taken or holds)
            active = holds
        elif kind == "else":
            outer, taken = frames[-1]
            active = outer and not taken
            frames[-1] = (outer, True)
        else:
            outer, _ = frames.pop()
            active = outer
        output.append("")
    return "\n".join(output)


def blank(match):
    return re.sub(r"[^\n]", " ", match.group(0))


def executable_lines(cobertura):
    lines = {}
    for line_class in ElementTree.parse(cobertura).getroot().iter("class"):
        name = line_class.get("filename")
        numbers = lines.setdefault(name, {})
        for line in line_class.iter("line"):
            number = int(line.get("number"))
            numbers[number] = numbers.get(number, False) or int(line.get("hits")) > 0
    return lines


def public_types(path):
    text = LITERAL.sub(blank, active_source(path.read_text()))
    starts = [0]
    for index, character in enumerate(text):
        if character == "\n":
            starts.append(index + 1)

    def line_of(offset):
        low, high = 0, len(starts)
        while high - low > 1:
            middle = (low + high) // 2
            if starts[middle] <= offset:
                low = middle
            else:
                high = middle
        return low + 1

    types = []
    stack = []
    index = 0
    pending = None
    while index < len(text):
        character = text[index]
        if character == "=" and text[index + 1:index + 2] == ">":
            if stack and stack[-1] is not None and pending is None:
                stack[-1]["body"] = True
        elif character == "{":
            if stack and stack[-1] is not None and pending is None:
                content = text[index + 1:text.find("}", index)]
                if not (ACCESSORS.fullmatch(content)):
                    stack[-1]["body"] = True
            stack.append(pending)
            pending = None
        elif character == "}":
            entry = stack.pop() if stack else None
            if entry is not None:
                entry["end"] = line_of(index)
        elif character == ";":
            pending = None
        elif character.isalpha() or character == "_":
            word = re.match(r"\w+", text[index:]).group(0)
            if word in ("struct", "class", "interface", "enum", "record") and (
                    index == 0 or text[index - 1].isspace()):
                before = text[max(0, text.rfind(";", 0, index), text.rfind("}", 0, index),
                                 text.rfind("{", 0, index)) + 1:index]
                before = re.sub(r"\[[^\]]*\]", " ", before)
                tokens = before.split()
                name_match = re.match(r"\s*(?:struct\s+|class\s+)?(\w+(?:\s*<[^<>{}();]*>)?)",
                                      text[index + len(word):])
                if tokens and all(token in MODIFIERS for token in tokens) or not tokens:
                    parent = next((e for e in reversed(stack) if e is not None), None)
                    is_public = "public" in tokens
                    if parent is not None and parent["kind"] == "interface":
                        is_public = parent["public"]
                    if is_public and name_match:
                        outer = [e["name"] for e in stack if e is not None and e["name"]]
                        qualified = ".".join(outer + [re.sub(r"\s+", "", name_match.group(1))])
                        pending = {"kind": word, "name": qualified,
                                   "start": line_of(index), "public": True, "end": 0,
                                   "children": [], "body": False}
                        if parent is not None:
                            parent["children"].append(pending)
                        types.append(pending)
                    else:
                        pending = {"kind": word, "name": "", "start": 0, "public": False,
                                   "end": 0, "children": [], "body": False}
            index += len(word)
            continue
        index += 1
    return types


def main():
    root = Path(sys.argv[1])
    lines = executable_lines(sys.argv[2])
    declarations = {}
    for path in sorted((root / "lib" / "std").rglob("*.csz")):
        relative = path.relative_to(root).as_posix()
        inside = path.relative_to(root / "lib" / "std").as_posix()
        numbers = next((lines[name] for name in lines
                        if name == inside or name.endswith("/" + relative)), {})
        for entry in public_types(path):
            if entry["end"] == 0:
                continue
            nested = set()
            for child in entry["children"]:
                nested.update(range(child["start"], child["end"] + 1))
            own = [n for n in numbers if entry["start"] <= n <= entry["end"] and n not in nested]
            record = declarations.setdefault(
                entry["name"], {"where": f"{relative}:{entry['start']}", "lines": 0, "hits": 0,
                          "body": False})
            record["body"] = record["body"] or entry["body"]
            record["lines"] += len(own)
            record["hits"] += sum(1 for n in own if numbers[n])
    unreached = [f"{name} ({record['where']})" for name, record in declarations.items()
                 if record["body"] and record["hits"] == 0]
    for line in unreached:
        print(line)
    return 1 if unreached else 0


sys.exit(main())
