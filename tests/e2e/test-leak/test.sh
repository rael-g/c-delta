set -euo pipefail

work="$(mktemp -d)"
trap 'rm -rf "$work" obj bin' EXIT

set +e
$CDC test test-leak.csproj > "$work/all" 2>&1
status=$?
set -e
test "$status" = 1
grep -qE '^ #[0-9]+ .*Program\.csz:24 in Sample\.Allocations\.Leaks$' "$work/all"
! grep -qE '^  #[0-9]+ \+?0x' "$work/all"
grep -v -e '^ ' -e '^error return trace:' -e '^stack ' "$work/all" > "$work/lines"
diff --strip-trailing-cr - "$work/lines" <<'END'
ok Sample.Allocations.Frees
fail Sample.Allocations.Leaks
leak: 16 bytes
leak: 16 bytes
fail Sample.Allocations.LeaksAndFails
assertion failed: expected true
leak: 16 bytes
error: Failed
fail Sample.Allocations.LeaksWithoutResult
leak: 16 bytes
ok Sample.Allocations.StartsClean
2 passed, 3 failed
END
