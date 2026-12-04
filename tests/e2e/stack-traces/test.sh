set -euo pipefail

work="$(mktemp -d)"
trap 'rm -rf "$work" obj bin' EXIT
export WINEDEBUG=-all

report() {
    set +e
    $CDC run stack-traces.csproj --mode "$1" > "$work/$1" 2>&1
    set -e
    grep -q '^panic: boom$' "$work/$1"
}

frames() {
    grep -qE '^ #0 .*Program\.cs:7 in Sample\.Program\.Inner$' "$1"
    grep -qE '^ #1 .*Program\.cs:10 in Sample\.Program\.Outer$' "$1"
    grep -qE '^ #2 .*Program\.cs:14 in Sample\.Program\.Main$' "$1"
}

report Debug
grep -qE '^stack [0-9a-f]{32}:$' "$work/Debug"
frames "$work/Debug"

report ReleaseFast
! grep -q '^stack ' "$work/ReleaseFast"

for target in x86_64-linux-gnu x86_64-linux-musl x86_64-windows-gnu; do
    $CDC build stack-traces.csproj --target "$target" -o "$work/$target/stack-traces"
    binary="$work/$target/stack-traces"
    runner=
    case $target in *windows*) runner=wine ;; esac
    set +e
    $runner "$binary" 2> "$work/saved"
    set -e
    grep -qE '^  #0 \+0x[0-9a-f]+' "$work/saved"
    $CDC symbolize "$work/saved" --output "$work/$target" > "$work/resolved"
    frames "$work/resolved"
done

rm "$work/x86_64-windows-gnu/stack-traces.symbols"
$CDC symbolize "$work/saved" --output "$work/x86_64-windows-gnu" > "$work/unresolved"
grep -qE '^ note: not resolved: no symbols for build [0-9a-f]{32}' "$work/unresolved"

$CDC build stack-traces.csproj --target wasm32-wasi-musl -o "$work/wasm/stack-traces.wasm"
grep -qP '_Program_Inner\t-\tSample\.Program\.Inner$' "$work/wasm/stack-traces.symbols"
