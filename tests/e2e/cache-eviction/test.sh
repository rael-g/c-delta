set -euo pipefail

work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
export XDG_CACHE_HOME="$work/cache"
cache="$XDG_CACHE_HOME/cdelta"
printf 'static class Program { static int Main() => 0; }\n' > "$work/main.csz"

build() {
    $CDC build "$work/main.csz" -o "$work/main" > "$work/log" 2>&1 || { cat "$work/log"; exit 1; }
}

age() {
    touch -d '40 days ago' "$@"
}

abandon() {
    mkdir -p "$cache/verdicts" "$cache/objects/abandoned" "$cache/files/abandoned" "$cache/zig/o/abandoned" "$cache/zig/h" "$cache/sources/fetched" "$cache/zig/o/recent"
    touch "$cache/verdicts/abandoned" "$cache/objects/abandoned/object" "$cache/files/abandoned/output" "$cache/zig/o/abandoned/object" "$cache/zig/h/abandoned.txt" "$cache/sources/fetched/file"
    age "$cache/verdicts/abandoned" "$cache/objects/abandoned/object" "$cache/objects/abandoned" "$cache/files/abandoned/output" "$cache/files/abandoned" "$cache/zig/o/abandoned/object" "$cache/zig/o/abandoned" \
        "$cache/zig/h/abandoned.txt" "$cache/sources/fetched/file" "$cache/sources/fetched"
}

stale_stamps() {
    touch -d '2 days ago' "$cache/verdicts/.evicted" "$cache/objects/.evicted" "$cache/files/.evicted" "$cache/zig/.evicted"
}

build
used="$(find "$cache/files" -mindepth 1 -maxdepth 1 -type d)"
test -n "$used"

abandon
touch "$cache/verdicts/.evicted" "$cache/objects/.evicted" "$cache/files/.evicted" "$cache/zig/.evicted"
age "$used"
build
test -e "$cache/verdicts/abandoned"
test -e "$cache/objects/abandoned"
test -e "$cache/files/abandoned"
test -e "$cache/zig/o/abandoned"
test -e "$cache/zig/h/abandoned.txt"

stale_stamps
age "$used"
build
test ! -e "$cache/verdicts/abandoned"
test ! -e "$cache/objects/abandoned"
test ! -e "$cache/files/abandoned"
test ! -e "$cache/zig/o/abandoned"
test ! -e "$cache/zig/h/abandoned.txt"
test -e "$cache/zig/o/recent"
test -e "$cache/sources/fetched/file"
test -n "$(find "$used" -maxdepth 0 -mmin -5)"
test "$(find "$cache/verdicts/.evicted" "$cache/objects/.evicted" "$cache/files/.evicted" "$cache/zig/.evicted" -mmin -5 | wc -l)" = 4

abandon
build
test -e "$cache/verdicts/abandoned"
test -e "$cache/objects/abandoned"
test -e "$cache/files/abandoned"
test -e "$cache/zig/o/abandoned"
