set -euo pipefail

work="$(mktemp -d)"
trap 'rm -rf "$work" */obj */*/obj' EXIT
triple=x86_64-linux-gnu

changed() {
    stat -c %z "$1"
}

$CDC build app/app.csproj -o "$work/out/app"
test "$(cd "$work" && ./out/app)" = "app data"
test "$(cat "$work/out/docs/readme.txt")" = readme
test "$(cat "$work/out/shelf-data/shelf.txt")" = shelf
test ! -e "$work/out/notes/ignored.txt"
test ! -e "$work/out/notes/never.txt"
test ! -e "$work/out/ignored.txt"

data="$(changed "$work/out/assets/data.txt")"
readme="$(changed "$work/out/docs/readme.txt")"
$CDC build app/app.csproj -o "$work/out/app"
test "$(changed "$work/out/assets/data.txt")" = "$data"
test "$(changed "$work/out/docs/readme.txt")" != "$readme"

touch -d '+1 hour' app/assets/data.txt
trap 'touch app/assets/data.txt; rm -rf "$work" */obj */*/obj' EXIT
$CDC build app/app.csproj -o "$work/out/app"
test "$(changed "$work/out/assets/data.txt")" != "$data"

$CDC build lib/shelf.csproj -o "$work/prefix"
test "$(cat "$work/prefix/share/shelf/shelf-data/shelf.txt")" = shelf

set +e
$CDC build clash/app/clash.csproj -o "$work/clash/clash" > "$work/clash.log" 2>&1
status=$?
set -e
test "$status" = 1
grep -q 'other.txt: error CD0001: ' "$work/clash.log" || { cat "$work/clash.log"; exit 1; }

$CDC publish app/app.csproj --target "$triple" -o "$work/published"
tar -tzf "$work/published/app-1.0.0-$triple.tar.gz" > "$work/listing"
grep -qx "app-1.0.0-$triple/assets/data.txt" "$work/listing" || { cat "$work/listing"; exit 1; }
grep -qx "app-1.0.0-$triple/docs/readme.txt" "$work/listing"
grep -qx "app-1.0.0-$triple/shelf-data/shelf.txt" "$work/listing"
if grep -q 'ignored.txt' "$work/listing"; then echo "the archive holds ignored.txt" >&2; exit 1; fi
