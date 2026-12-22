set -euo pipefail

work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
export MSBUILDDISABLENODEREUSE=1
provider="$(cd ../../../packages/CDelta.Vcpkg/msbuild && pwd)"
cmake_provider="$(cd ../../../packages/CDelta.CMake/msbuild && pwd)"

cat > "$work/pin.proj" <<XML
<Project>
  <Import Project="$cmake_provider/CDelta.CMake.props" />
  <Import Project="$cmake_provider/CDelta.CMake.targets" />
  <Import Project="$provider/CDelta.Vcpkg.props" />
  <Import Project="$provider/CDelta.Vcpkg.targets" />
</Project>
XML

resolved() {
    local property="$1"
    shift
    dotnet msbuild "$work/pin.proj" -t:CDeltaVcpkgResolve -getProperty:"$property" -nologo "$@"
}

version="$(grep -o '<CDeltaVcpkgVersion>[^<]*' "$provider/CDelta.Vcpkg.props" | cut -d'>' -f2)"
base="https://github.com/microsoft/vcpkg-tool/releases/download/$version"
declare -A asset=(
    [linux-x86_64]=vcpkg-glibc
    [linux-aarch64]=vcpkg-glibc-arm64
    [macos-universal]=vcpkg-macos
    [windows-x86_64]=vcpkg.exe
    [windows-arm64]=vcpkg-arm64.exe
)
for host in "${!asset[@]}"; do
    test "$(resolved CDeltaVcpkgResolvedUrl -p:CDeltaVcpkgHost=$host)" = "$base/${asset[$host]}"
    hash="$(resolved CDeltaVcpkgResolvedSha256 -p:CDeltaVcpkgHost=$host)"
    [[ "$hash" =~ ^[0-9a-f]{64}$ ]]
done

case "$(uname -m)" in
    aarch64) native=linux-aarch64 ;;
    *) native=linux-x86_64 ;;
esac
test "$(resolved CDeltaVcpkgHost)" = "$native"
test "$(resolved CDeltaVcpkgResolvedUrl)" = "$base/${asset[$native]}"

test "$(resolved CDeltaVcpkgResolvedUrl -p:CDeltaVcpkgUrl=file:///mirror/vcpkg -p:CDeltaVcpkgSha256=$(printf 'A%.0s' {1..64}))" = "file:///mirror/vcpkg"
test "$(resolved CDeltaVcpkgResolvedSha256 -p:CDeltaVcpkgUrl=file:///mirror/vcpkg -p:CDeltaVcpkgSha256=$(printf 'A%.0s' {1..64}))" = "$(printf 'a%.0s' {1..64})"

set +e
dotnet msbuild "$work/pin.proj" -t:CDeltaVcpkgResolve -nologo -p:CDeltaVcpkgUrl=file:///mirror/vcpkg > "$work/half.log" 2>&1
status=$?
set -e
test "$status" != 0
grep -q "error CD0001" "$work/half.log" || { cat "$work/half.log"; exit 1; }

set +e
dotnet msbuild "$work/pin.proj" -t:CDeltaVcpkgResolve -nologo -p:CDeltaVcpkgHost=freebsd-x86_64 > "$work/unknown.log" 2>&1
status=$?
set -e
test "$status" != 0
grep -q "pins no vcpkg for the host 'freebsd-x86_64'" "$work/unknown.log" || { cat "$work/unknown.log"; exit 1; }
