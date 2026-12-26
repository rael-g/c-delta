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
    grep -qE '^ #0 .*Program\.csz:7 in Sample\.Program\.Inner$' "$1"
    grep -qE '^ #1 .*Program\.csz:10 in Sample\.Program\.Outer$' "$1"
    grep -qE '^ #2 .*Program\.csz:14 in Sample\.Program\.Main$' "$1"
}

inlined() {
    grep -qE '^ #[0-9] .*Program\.csz:7 in Sample\.Program\.Inner$' "$1"
    grep -qE '^ #[0-9] .*Program\.csz:10 in Sample\.Program\.Outer$' "$1"
    grep -qE '^ #[0-9] .*Program\.csz:14 in Sample\.Program\.Main$' "$1"
}

report Debug
grep -qE '^stack [0-9a-f]{32}:$' "$work/Debug"
frames "$work/Debug"

report ReleaseFast
if grep -q '^stack ' "$work/ReleaseFast"; then echo "a ReleaseFast run has a stack report" >&2; exit 1; fi

sysroot="${CDELTA_SYSROOT_AARCH64_LINUX_GNU:-/usr/aarch64-linux-gnu}"
saved() {
    local target="$1" mode="$2" runner=
    $CDC build stack-traces.csproj --target "$target" --mode "$mode" -o "$work/$target/stack-traces"
    case $target in
        *windows*) runner=wine ;;
        aarch64-*) runner="qemu-aarch64 -L $sysroot" ;;
    esac
    set +e
    (ulimit -c 0 && exec $runner "$work/$target/stack-traces" 2> "$work/saved")
    set -e
    grep -qE '^  #0 \+0x[0-9a-f]+' "$work/saved"
    test "$(grep -cE '^  #[0-9]+ \+0xf[0-9a-f]{15}' "$work/saved")" = 0
    $CDC symbolize "$work/saved" --output "$work/$target" > "$work/resolved"
}

targets=(x86_64-linux-gnu)
if [[ -n "${CDELTA_FULL:-}" ]]; then
    targets+=(x86_64-linux-musl aarch64-linux-gnu x86_64-windows-gnu)
fi

for target in "${targets[@]}"; do
    saved "$target" Debug
    frames "$work/resolved"
    saved "$target" ReleaseSafe
    inlined "$work/resolved"
done

last="${targets[-1]}"
rm "$work/$last/stack-traces.symbols"
$CDC symbolize "$work/saved" --output "$work/$last" > "$work/unresolved"
grep -qE '^ note: not resolved: no symbols for build [0-9a-f]{32}' "$work/unresolved"

if [[ -n "${CDELTA_FULL:-}" ]]; then
    $CDC build stack-traces.csproj --target aarch64-macos-none -o "$work/macos/stack-traces"
    test -d "$work/macos/stack-traces.dSYM"
    identifier="$(sed -n '1s/^cdelta-symbols 1 //p' "$work/macos/stack-traces.symbols")"
    printf 'stack %s:\n  #0 +0x10\n' "$identifier" > "$work/macos/report"
    $CDC symbolize "$work/macos/report" --output "$work/macos" > "$work/macos/resolved"
    if grep -q 'not resolved' "$work/macos/resolved"; then echo "symbolize did not resolve with the dSYM" >&2; exit 1; fi
    rm -r "$work/macos/stack-traces.dSYM"
    $CDC symbolize "$work/macos/report" --output "$work/macos" > "$work/macos/unresolved"
    grep -q ' note: not resolved: no dSYM for .*stack-traces$' "$work/macos/unresolved"

    $CDC build stack-traces.csproj --target wasm32-wasi-musl -o "$work/wasm/stack-traces.wasm"
    grep -qP '_Program_Inner\t-\tSample\.Program\.Inner$' "$work/wasm/stack-traces.symbols"
fi
