set -euo pipefail

work="$(mktemp -d)"
trap 'rm -rf "$work" */obj */bin' EXIT

$CDC publish app/app.csproj --target x86_64-linux-gnu -o "$work/linux"
archive="$work/linux/app-2.1.0-x86_64-linux-gnu.tar.gz"
test -f "$archive"
test -f "$work/linux/app.symbols"
test -x "$work/linux/app"
mkdir "$work/unpacked"
tar -xzf "$archive" -C "$work/unpacked"
published="$work/unpacked/app-2.1.0-x86_64-linux-gnu"
test -x "$published/app"
test -f "$published/licenses/app/LICENSE"
test -f "$published/licenses/base/NOTICE.txt"
test ! -e "$published/app.symbols"
llvm-readelf -S "$work/linux/app" > "$work/built.sections"
llvm-readelf -S "$published/app" > "$work/published.sections"
grep -q '\.debug_info' "$work/built.sections"
if grep -q '\.debug_info' "$work/published.sections"; then echo "the published program has debug information" >&2; exit 1; fi

set +e
"$published/app" 2> "$work/report"
set -e
$CDC symbolize "$work/report" --output "$work/linux" > "$work/resolved"
grep -q 'Program.csz:7' "$work/resolved" || { cat "$work/report" "$work/resolved"; exit 1; }

if [[ -n "${CDELTA_FULL:-}" ]]; then
    $CDC publish app/app.csproj --target x86_64-windows-gnu
    test -f app/bin/Release/x86_64-windows-gnu/app-2.1.0-x86_64-windows-gnu.zip
    unzip -l app/bin/Release/x86_64-windows-gnu/app-2.1.0-x86_64-windows-gnu.zip > "$work/zip.listing"
    grep -q 'app-2.1.0-x86_64-windows-gnu/app.exe' "$work/zip.listing"

    $CDC publish app/app.csproj --target aarch64-macos-none -o "$work/macos"
    test -d "$work/macos/app.dSYM"
    test -f "$work/macos/app.symbols"
    tar -tf "$work/macos/"app-2.1.0-aarch64-macos-none.* > "$work/macos.listing"
    grep -q 'app-2.1.0-aarch64-macos-none/app$' "$work/macos.listing"
    if grep -q 'dSYM' "$work/macos.listing"; then echo "the macOS archive holds the dSYM" >&2; exit 1; fi
fi

$CDC publish base/base.csproj --target x86_64-linux-gnu -o "$work/library"
tar -tzf "$work/library/base-1.0.0-x86_64-linux-gnu.tar.gz" > "$work/listing"
grep -qx 'base-1.0.0-x86_64-linux-gnu/lib/libbase.a' "$work/listing" || { cat "$work/listing"; exit 1; }
if grep -q '\.symbols$' "$work/listing"; then echo "the library archive holds a symbols file" >&2; exit 1; fi
test -f "$work/library/base.symbols"

set +e
$CDC publish app/app.csproj > /dev/null 2>&1
status=$?
set -e
test "$status" = 2
