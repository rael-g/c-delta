set -euo pipefail

work="$(mktemp -d)"
trap 'rm -rf "$work" */obj */bin' EXIT

$CDC build app/app.csproj -o "$work/program"
set +e
"$work/program"
status=$?
set -e
test "$status" = 3
nm "$work/program" > "$work/symbols"
if grep -q probe_value "$work/symbols"; then echo "the program holds probe_value" >&2; exit 1; fi

$CDC test app/app.csproj > "$work/tests"
diff - "$work/tests" <<'END'
ok Program.Probed
1 passed, 0 failed
END

set +e
$CDC build bad/bad.csproj -o "$work/bad" > "$work/bad.log" 2>&1
status=$?
set -e
test "$status" = 1
grep -q 'CD0014' "$work/bad.log"
grep -q 'bad/Program.csz(5,' "$work/bad.log"
