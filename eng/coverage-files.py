import re
import sys
import xml.etree.ElementTree as ElementTree

REPOSITORY_PATH = re.compile(r"(?:^|/)((?:lib/std|packages)/.*)$")

hit_lines = {}
for line_class in ElementTree.parse(sys.argv[1]).getroot().iter("class"):
    match = REPOSITORY_PATH.search(line_class.get("filename"))
    if match is None:
        continue
    lines = hit_lines.setdefault(match.group(1), {})
    for line in line_class.iter("line"):
        number = int(line.get("number"))
        lines[number] = lines.get(number, False) or int(line.get("hits")) > 0

for path in sorted(hit_lines):
    lines = hit_lines[path]
    print("/" + path, sum(lines.values()), len(lines))
