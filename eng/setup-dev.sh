#!/usr/bin/env bash
set -euo pipefail

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
git -C "$root" config core.hooksPath eng/hooks

packages=(llvm qemu-user libc6-arm64-cross wine64 clang libclang-rt-dev gcc zlib1g-dev libsqlite3-dev libvulkan-dev cmake pkg-config libcurl4-openssl-dev libelf-dev libdw-dev libssl-dev binutils-dev libiberty-dev python3 xvfb libnss3 libasound2t64 libgbm1 libgtk-3-0t64 ninja-build git curl zip unzip adr-tools zstd shellcheck)
sysroot="${CDELTA_SYSROOT_AARCH64_LINUX_GNU:-/usr/aarch64-linux-gnu}"

missing=()
for package in "${packages[@]}"; do
    if ! dpkg -s "$package" > /dev/null 2>&1; then
        missing+=("$package")
    fi
done

if [[ ${#missing[@]} -gt 0 ]]; then
    sudo apt-get update
    sudo apt-get install -y "${missing[@]}"
fi

tcc_commit="49ed952"
if ! tcc -v 2>/dev/null | grep -q "@$tcc_commit"; then
    tcc_source="$(mktemp -d)"
    git clone --quiet https://repo.or.cz/tinycc.git "$tcc_source"
    git -C "$tcc_source" checkout --quiet "$tcc_commit"
    (cd "$tcc_source" && ./configure --prefix=/usr/local > /dev/null && make -j"$(nproc)" > /dev/null && sudo make install > /dev/null)
    rm -rf "$tcc_source"
fi

docir_tag="v0.2.0"
if [[ "$(docir version 2>/dev/null || true)" != *"${docir_tag#v}"* ]]; then
    docir_source="$(mktemp -d)"
    git clone --quiet --branch "$docir_tag" --depth 1 https://github.com/rael-g/docir "$docir_source"
    (cd "$docir_source" && zig build -Doptimize=ReleaseSafe --prefix /tmp/docir-prefix > /dev/null && sudo install -m 755 /tmp/docir-prefix/bin/docir /usr/local/bin/docir)
    rm -rf "$docir_source" /tmp/docir-prefix
fi

kcov_tag="v43"
if ! kcov --version 2>/dev/null | grep -q "${kcov_tag#v}"; then
    kcov_source="$(mktemp -d)"
    git clone --quiet --branch "$kcov_tag" --depth 1 https://github.com/SimonKagstrom/kcov "$kcov_source"
    (cd "$kcov_source" && cmake -S . -B build -DCMAKE_BUILD_TYPE=Release -DCMAKE_INSTALL_PREFIX=/usr/local > /dev/null && cmake --build build -j"$(nproc)" > /dev/null && sudo cmake --install build > /dev/null)
    rm -rf "$kcov_source"
fi

vcpkg_props="$root/packages/CDelta.Vcpkg/msbuild/CDelta.Vcpkg.props"
vcpkg_root="$HOME/.local/share/vcpkg"
vcpkg_host="linux-x86_64"
if [[ "$(uname -m)" == aarch64 ]]; then
    vcpkg_host="linux-aarch64"
fi
vcpkg_property() { sed -n "s|.*<$1>\(.*\)</$1>.*|\1|p" "$vcpkg_props"; }
vcpkg_release() { grep -A2 "Include=\"$vcpkg_host\"" "$vcpkg_props" | sed -n "s|.*$1=\"\([^\"]*\)\".*|\1|p"; }
vcpkg_commit="$(vcpkg_property CDeltaVcpkgCommit)"
vcpkg_sha256="$(vcpkg_release Sha256)"
if [[ "$(git -C "$vcpkg_root" rev-parse HEAD 2>/dev/null || true)" != "$vcpkg_commit" ]]; then
    rm -rf "$vcpkg_root"
    git init --quiet "$vcpkg_root"
    git -C "$vcpkg_root" fetch --quiet --depth 1 "$(vcpkg_property CDeltaVcpkgRegistry)" "$vcpkg_commit"
    git -C "$vcpkg_root" checkout --quiet --detach FETCH_HEAD
fi
if ! echo "$vcpkg_sha256  $vcpkg_root/vcpkg" | sha256sum --check --status 2>/dev/null; then
    curl -sSfL -o "$vcpkg_root/vcpkg" "$(vcpkg_release Url)"
    echo "$vcpkg_sha256  $vcpkg_root/vcpkg" | sha256sum --check --status
    chmod +x "$vcpkg_root/vcpkg"
fi
mkdir -p "$HOME/.local/bin"
ln -sf "$vcpkg_root/vcpkg" "$HOME/.local/bin/vcpkg"

fail=0

require_version() {
    local name="$1" minimum="$2" actual="$3"
    if [[ -z "$actual" ]] || [[ "$(printf '%s\n%s\n' "$minimum" "$actual" | sort -V | head -n1)" != "$minimum" ]]; then
        echo "missing or too old: $name (need $minimum or newer, found '${actual:-none}')" >&2
        fail=1
    fi
}

dotnet_version="$(dotnet --version 2>/dev/null | cut -d. -f1,2 || true)"
zig_version="$(zig version 2>/dev/null || true)"
clang_version="$(clang --version 2>/dev/null | grep -o 'version [0-9.]*' | head -n1 | cut -d' ' -f2 || true)"
gcc_version="$(gcc -dumpversion 2>/dev/null || true)"
tcc_version="$(tcc -v 2>/dev/null | grep -o 'version [0-9.]*' | head -n1 | cut -d' ' -f2 || true)"
kcov_version="$(kcov --version 2>/dev/null | grep -o '[0-9][0-9.]*' | head -n1 || true)"
wine_version="$(wine --version 2>/dev/null | grep -o '[0-9][0-9.]*' | head -n1 || true)"

require_version ".NET SDK" "10.0" "$dotnet_version"
require_version "zig" "0.15.1" "$zig_version"
require_version "clang" "18" "$clang_version"
require_version "gcc" "13" "$gcc_version"
require_version "tcc" "0.9.28" "$tcc_version"
require_version "kcov" "42" "$kcov_version"
require_version "wine" "9" "$wine_version"

if ! command -v vcpkg > /dev/null 2>&1; then
    echo "missing: vcpkg in the PATH, installed in $HOME/.local/bin" >&2
    fail=1
fi

if ! command -v qemu-aarch64 > /dev/null 2>&1; then
    echo "missing: qemu-aarch64" >&2
    fail=1
fi

if [[ ! -d "$sysroot" ]]; then
    echo "missing: aarch64 sysroot at $sysroot" >&2
    fail=1
fi

exit "$fail"
