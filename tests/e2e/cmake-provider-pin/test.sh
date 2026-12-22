set -euo pipefail

work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
export MSBUILDDISABLENODEREUSE=1
provider="$(cd ../../../packages/CDelta.CMake/msbuild && pwd)"

cat > "$work/pin.proj" <<XML
<Project>
  <Import Project="$provider/CDelta.CMake.props" />
  <Import Project="$provider/CDelta.CMake.targets" />
</Project>
XML

resolved() {
    local property="$1"
    shift
    dotnet msbuild "$work/pin.proj" -t:CDeltaCMakeResolve -getProperty:"$property" -nologo "$@"
}

version="$(grep -o '<CDeltaCMakeVersion>[^<]*' "$provider/CDelta.CMake.props" | cut -d'>' -f2)"
for host in linux-x86_64 linux-aarch64 macos-universal windows-x86_64 windows-arm64; do
    extension=tar.gz
    if [[ "$host" == windows-* ]]; then extension=zip; fi
    url="$(resolved CDeltaCMakeResolvedUrl -p:CDeltaCMakeHost=$host)"
    test "$url" = "https://github.com/Kitware/CMake/releases/download/v$version/cmake-$version-$host.$extension"
    hash="$(resolved CDeltaCMakeResolvedSha256 -p:CDeltaCMakeHost=$host)"
    [[ "$hash" =~ ^[0-9a-f]{64}$ ]]
done

case "$(uname -m)" in
    aarch64) native=linux-aarch64 ;;
    *) native=linux-x86_64 ;;
esac
test "$(resolved CDeltaCMakeHost)" = "$native"
test "$(resolved CDeltaCMakeResolvedUrl)" = "https://github.com/Kitware/CMake/releases/download/v$version/cmake-$version-$native.tar.gz"

test "$(resolved CDeltaCMakeResolvedUrl -p:CDeltaCMakeUrl=file:///mirror/cmake.tar.gz -p:CDeltaCMakeSha256=$(printf 'A%.0s' {1..64}))" = "file:///mirror/cmake.tar.gz"
test "$(resolved CDeltaCMakeResolvedSha256 -p:CDeltaCMakeUrl=file:///mirror/cmake.tar.gz -p:CDeltaCMakeSha256=$(printf 'A%.0s' {1..64}))" = "$(printf 'a%.0s' {1..64})"

set +e
dotnet msbuild "$work/pin.proj" -t:CDeltaCMakeResolve -nologo -p:CDeltaCMakeUrl=file:///mirror/cmake.tar.gz > "$work/half.log" 2>&1
status=$?
set -e
test "$status" != 0
grep -q "error CD0001" "$work/half.log" || { cat "$work/half.log"; exit 1; }

set +e
dotnet msbuild "$work/pin.proj" -t:CDeltaCMakeResolve -nologo -p:CDeltaCMakeHost=freebsd-x86_64 > "$work/unknown.log" 2>&1
status=$?
set -e
test "$status" != 0
grep -q "pins no CMake for the host 'freebsd-x86_64'" "$work/unknown.log" || { cat "$work/unknown.log"; exit 1; }

ninja() {
    local property="$1"
    shift
    dotnet msbuild "$work/pin.proj" -t:CDeltaNinjaResolve -getProperty:"$property" -nologo "$@"
}

ninja_version="$(grep -o '<CDeltaNinjaVersion>[^<]*' "$provider/CDelta.CMake.props" | cut -d'>' -f2)"
ninja_base="https://github.com/ninja-build/ninja/releases/download/v$ninja_version"
declare -A asset=(
    [linux-x86_64]=ninja-linux.zip
    [linux-aarch64]=ninja-linux-aarch64.zip
    [macos-universal]=ninja-mac.zip
    [windows-x86_64]=ninja-win.zip
    [windows-arm64]=ninja-winarm64.zip
)
for host in "${!asset[@]}"; do
    test "$(ninja CDeltaNinjaResolvedUrl -p:CDeltaCMakeHost=$host)" = "$ninja_base/${asset[$host]}"
    hash="$(ninja CDeltaNinjaResolvedSha256 -p:CDeltaCMakeHost=$host)"
    [[ "$hash" =~ ^[0-9a-f]{64}$ ]]
done
test "$(ninja CDeltaNinjaResolvedUrl)" = "$ninja_base/${asset[$native]}"
test "$(ninja CDeltaNinjaResolvedUrl -p:CDeltaNinjaUrl=file:///mirror/ninja.zip -p:CDeltaNinjaSha256=$(printf 'A%.0s' {1..64}))" = "file:///mirror/ninja.zip"
test "$(ninja CDeltaNinjaResolvedSha256 -p:CDeltaNinjaUrl=file:///mirror/ninja.zip -p:CDeltaNinjaSha256=$(printf 'A%.0s' {1..64}))" = "$(printf 'a%.0s' {1..64})"

set +e
dotnet msbuild "$work/pin.proj" -t:CDeltaNinjaResolve -nologo -p:CDeltaNinjaUrl=file:///mirror/ninja.zip > "$work/half.log" 2>&1
status=$?
set -e
test "$status" != 0
grep -q "error CD0001" "$work/half.log" || { cat "$work/half.log"; exit 1; }
