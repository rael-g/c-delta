set -euo pipefail

work="$(mktemp -d)"
trap 'rm -rf "$work" obj bin' EXIT
export WINEDEBUG=-all
sysroot="${CDELTA_SYSROOT_AARCH64_LINUX_GNU:-/usr/aarch64-linux-gnu}"
longest=1025

head -c "$longest" /dev/urandom > "$work/data"
mkdir "$work/messages"
messages=()
for ((length = 0; length <= longest; length++)); do
    head -c "$length" "$work/data" > "$work/messages/$length"
    messages+=("$work/messages/$length")
done
for bits in 256 384 512; do
    "sha${bits}sum" "${messages[@]}" | cut -d' ' -f1 > "$work/sha$bits"
done
paste -d'\n' "$work/sha256" "$work/sha384" "$work/sha512" > "$work/expected"

check() {
    local target="$1" mode="$2"
    shift 2
    $CDC build app.csproj --target "$target" -p:OptimizeMode="$mode" -o "$work/$target-$mode/app"
    "$@" "$work/$target-$mode/app" < "$work/data" | tr -d '\r' > "$work/actual"
    cmp "$work/expected" "$work/actual" || { echo "$target $mode differs" >&2; exit 1; }
}

for mode in Debug ReleaseFast; do
    check x86_64-linux-gnu "$mode" env
    if [[ -n "${CDELTA_FULL:-}" ]]; then
        check aarch64-linux-gnu "$mode" qemu-aarch64 -L "$sysroot"
        check x86_64-windows-gnu "$mode" wine
    fi
done

$CDC publish app.csproj --target x86_64-linux-gnu -o "$work/published"
tar -tzf "$work/published/"app-*.tar.gz > "$work/listing"
grep -q '/licenses/CDelta.Std/BearSSL/LICENSE.txt$' "$work/listing"
