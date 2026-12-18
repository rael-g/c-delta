set -euo pipefail

work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT

python3 -I - "$work/names.csz" <<'PY'
import sys

members = ",\n".join(f"    E{number}" for number in range(65536))
with open(sys.argv[1], "w", encoding="utf-8") as handle:
    handle.write(f"enum Many\n{{\n{members}\n}}\n\nstatic class Program\n{{\n    static Result<int, Many> Fails() => Many.E0;\n\n    static int Main() => Fails().Catch(0);\n}}\n")
PY

set +e
$CDC build "$work/names.csz" -o "$work/out" > "$work/standard" 2> "$work/errors"
status=$?
set -e
test "$status" = 1
test ! -s "$work/standard"
grep -q 'error CD3010: ' "$work/errors"
