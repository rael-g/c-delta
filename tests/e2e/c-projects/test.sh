set -euo pipefail

work="$(mktemp -d)"
trap 'rm -rf "$work" c-only/obj headers/lib/obj headers/app/obj' EXIT

run() {
    set +e
    "$1" > "$work/output"
    status=$?
    set -e
}

$CDC build c-only/c-only.csproj -o "$work/c-only"
run "$work/c-only"
test "$status" = 3
test "$(cat "$work/output")" = "from c"

$CDC build headers/app/app.csproj -o "$work/headers"
run "$work/headers"
test "$status" = 4
test "$(cat "$work/output")" = 42
