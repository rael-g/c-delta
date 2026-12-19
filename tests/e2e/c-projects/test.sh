set -euo pipefail

work="$(mktemp -d)"
trap 'rm -rf "$work" c-only/obj mixed/obj headers/lib/obj headers/app/obj' EXIT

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

$CDC build mixed/mixed.csproj -o "$work/mixed"
run "$work/mixed"
test "$status" = 5
test "$(cat "$work/output")" = 42

$CDC build headers/app/app.csproj -o "$work/headers"
run "$work/headers"
test "$status" = 4
test "$(cat "$work/output")" = 42

for option in -p:LibraryKind=Shared --property:LibraryKind=Shared; do
    shared="$work/shared${option%%:*}"
    $CDC build headers/lib/greeting.csproj -o "$shared" "$option"
    test -f "$shared/lib/libgreeting.so"
done
$CDC build headers/lib/greeting.csproj -o "$work/headers-static"
test -f "$work/headers-static/lib/libgreeting.a"
