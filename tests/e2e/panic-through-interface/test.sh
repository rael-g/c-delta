set -euo pipefail

work="$(mktemp -d)"
trap 'status=$?; [[ $status == 0 ]] || cat "$work"/* 2>&1; rm -rf "$work" obj bin; exit $status' EXIT

set +e
$CDC run panic-through-interface.csproj --mode Debug > "$work/out" 2>&1
set -e
grep -qE '^ #0 .*Program\.csz:14 in Sample\.Boom\.Go$' "$work/out"
grep -qE '^ #[0-9]+ .*Program\.csz:24 in Sample\.Program\.Main$' "$work/out"
if grep -qE '^  #[0-9]+ \+?0x' "$work/out"; then echo "the stack trace has a frame without a symbol" >&2; exit 1; fi
