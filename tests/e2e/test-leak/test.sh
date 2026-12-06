set -euo pipefail

work="$(mktemp -d)"
trap 'rm -rf "$work" obj bin' EXIT

set +e
$CDC test test-leak.csproj > "$work/all" 2>&1
status=$?
set -e
test "$status" = 1
grep -v -e '^ ' -e '^error return trace:' -e '^stack ' "$work/all" > "$work/lines"
diff --strip-trailing-cr - "$work/lines" <<'END'
ok Sample.Allocations.Frees
fail Sample.Allocations.Leaks
leak: 2 blocks
fail Sample.Allocations.LeaksAndFails
assertion failed: expected true
error: Failed
leak: 1 blocks
fail Sample.Allocations.LeaksWithoutResult
leak: 1 blocks
ok Sample.Allocations.StartsClean
2 passed, 3 failed
END
