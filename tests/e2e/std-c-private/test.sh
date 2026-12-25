set -euo pipefail

work="$(mktemp -d)"
trap 'rm -rf "$work" one/obj one/bin two/obj two/bin' EXIT
export WINEDEBUG=-all

std_names='^(br_|cdelta_std_)'
digest=ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad
changed=bb7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad

cp -r "$(dirname "${CDC##* }")/lib" "$work/other-lib"
sed -i 's/^\tsha2small_out(cc, dst, 8);$/&\n\t*(unsigned char *)dst ^= 1;/' "$work/other-lib/std/Crypto/BearSSL/src/hash/sha2small.c"
grep -q 'dst ^= 1' "$work/other-lib/std/Crypto/BearSSL/src/hash/sha2small.c"

build() {
    local project="$1" target="$2" toolchain="$3" into="$4"
    $CDC build "$project/digest.csproj" --target "$target" --toolchain "$toolchain" -p:Kind="${5:-Static}" -o "$into"
}

archive() {
    ls "$1"/lib/*digest-*.a "$1"/lib/*digest-*.lib 2> /dev/null | head -n 1 || true
}

expect() {
    local first="$1" second="$2"
    shift 2
    local actual
    actual="$("$@" | tr -d '\r' | tr '\n' ' ')"
    test "$actual" = "$first $second " || { echo "expected $first $second, got $actual" >&2; exit 1; }
}

private() {
    local name="$1" library="$2" prefix
    prefix="$(tr -c 'A-Za-z0-9_' '_' < <(printf '%s' "$name"))_$(printf '%s' "$name" | sha256sum | cut -c1-8)_"
    llvm-nm --defined-only --extern-only --format=just-symbols "$library" > "$work/names"
    if grep -E "$std_names" "$work/names"; then
        echo "$library defines names of the std" >&2
        exit 1
    fi

    grep -qx "${prefix}br_sha256_init" "$work/names"
    grep -qx "${prefix}cdelta_std_sha256" "$work/names"
}

exports_none() {
    if llvm-nm -D --defined-only --format=just-symbols "$1" | grep -E 'br_|cdelta_std_'; then
        echo "$1 exports names of the std" >&2
        exit 1
    fi
}

check() {
    local target="$1" toolchain="$2" into="$work/$1-$2" run=() link
    case "$toolchain" in
        zig) link=(zig cc -target "$target") ;;
        *) link=("$toolchain") ;;
    esac
    local program="$into/program"
    if [[ "$target" == *windows* ]]; then
        run=(wine)
        program="$program.exe"
    fi

    build one "$target" "$toolchain" "$into/one"
    build two "$target" "$toolchain" "$into/two"
    CDELTA_LIB="$work/other-lib" build two "$target" "$toolchain" "$into/changed"
    local one two other
    one="$(archive "$into/one")"
    two="$(archive "$into/two")"
    other="$(archive "$into/changed")"

    "${link[@]}" main.c -Wl,--whole-archive "$one" "$two" -Wl,--no-whole-archive -o "$program"
    expect "$digest" "$digest" "${run[@]}" "$program"
    "${link[@]}" main.c "$one" "$other" -o "$program"
    expect "$digest" "$changed" "${run[@]}" "$program"
    "${link[@]}" main.c "$other" "$one" -o "$program"
    expect "$digest" "$changed" "${run[@]}" "$program"

    private digest-one "$one"
    private digest-two "$two"

    if [[ "$target" == *linux* && "$toolchain" != gcc ]]; then
        "${link[@]}" -shared -fPIC user.c -Wl,--whole-archive "$one" "$two" -Wl,--no-whole-archive -o "$into/libuser.so"
        "${link[@]}" host.c "$into/libuser.so" -Wl,-rpath,"$into" -o "$into/host"
        "$into/host"
        exports_none "$into/libuser.so"
    fi

    if [[ "$target" == *linux* ]]; then
        exports_none "$program"
    fi

    build one "$target" "$toolchain" "$into/shared" Shared
    if [[ "$target" == *linux* ]]; then
        exports_none "$into/shared/lib/libdigest-one.so.1.0.0"
    else
        exported="$(llvm-readobj --coff-exports "$into/shared/bin/digest-one.dll" | awk '$1 == "Name:" { print $2 }' | tr '\n' ' ')"
        test "$exported" = "a_sha256 "
    fi
}

check x86_64-linux-gnu zig
check x86_64-linux-gnu gcc
check x86_64-linux-gnu clang
if [[ -n "${CDELTA_FULL:-}" ]]; then
    check x86_64-windows-gnu zig
fi
