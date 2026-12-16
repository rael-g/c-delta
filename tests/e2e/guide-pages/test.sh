set -euo pipefail

root="$(cd ../../.. && pwd)"

python3 -I - "$root" <<'PY'
import glob
import os
import re
import sys

root = sys.argv[1]
pattern = re.compile(r"From `([^`]+)`:\n\n```csharp\n(.*?)\n```", re.S)
failures = []
for page in sorted(glob.glob(os.path.join(root, "docs/guide/*.md"))):
    with open(page, encoding="utf-8") as handle:
        text = handle.read()
    for match in pattern.finditer(text):
        with open(os.path.join(root, match.group(1)), encoding="utf-8") as sample:
            if sample.read().rstrip("\n") != match.group(2):
                failures.append(f"{os.path.relpath(page, root)}: differs from {match.group(1)}")
    if text.count("From `") != len(pattern.findall(text)):
        failures.append(f"{os.path.relpath(page, root)}: a From block is malformed")
if failures:
    print("\n".join(failures), file=sys.stderr)
    sys.exit(1)
PY
