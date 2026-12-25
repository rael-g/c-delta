set -euo pipefail

root="$(cd ../../.. && pwd)"

python3 -I - "$root" <<'PY'
import glob
import os
import re
import sys

root = sys.argv[1]
pattern = re.compile(r"From `([^`]+)`(, in part)?:\n\n```\w+\n(.*?)\n```", re.S)
failures = []
for page in sorted(glob.glob(os.path.join(root, "docs/guide/*.md"))):
    with open(page, encoding="utf-8") as handle:
        text = handle.read()
    for match in pattern.finditer(text):
        name, part, block = match.groups()
        with open(os.path.join(root, name), encoding="utf-8") as sample:
            content = sample.read()
        if part:
            lines = {line.strip().rstrip("{").strip() for line in content.splitlines()}
            missing = [line for line in block.splitlines() if line.strip().rstrip("{").strip() not in lines]
            if missing:
                failures.append(f"{os.path.relpath(page, root)}: not in {name}: {missing[0].strip()}")
        elif content.rstrip("\n") != block:
            failures.append(f"{os.path.relpath(page, root)}: differs from {name}")
    if text.count("From `") != len(pattern.findall(text)):
        failures.append(f"{os.path.relpath(page, root)}: a From block is malformed")
if failures:
    print("\n".join(failures), file=sys.stderr)
    sys.exit(1)
PY
