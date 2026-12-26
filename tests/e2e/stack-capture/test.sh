set -euo pipefail

work="$(mktemp -d)"
trap 'status=$?; [[ $status == 0 ]] || cat "$work"/* 2>&1; rm -rf "$work" obj bin; exit $status' EXIT

$CDC run stack-capture.csproj --mode Debug > "$work/Debug" 2>&1
grep -qE '^ #0 .*Program\.csz:[0-9]+ in Sample\.Program\.Inner$' "$work/Debug"

$CDC run stack-capture.csproj --mode ReleaseFast > "$work/ReleaseFast" 2>&1
if grep -q ' #0 ' "$work/ReleaseFast"; then echo "a ReleaseFast run has a stack trace" >&2; exit 1; fi
