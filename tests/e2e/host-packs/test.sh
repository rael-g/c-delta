set -euo pipefail

root="$(cd ../../.. && pwd)"
source "$root/eng/dotnet-env.sh"

libclang_hosts() {
    dotnet msbuild "$root/src/CDelta.Frontend.C/CDelta.Frontend.C.csproj" "$@" -getItem:PackageReference |
        sed -n 's/.*"Identity": "libclang\.runtime\.\([^"]*\)".*/\1/p' | LC_ALL=C sort | tr '\n' ' '
}

host="$(dotnet msbuild "$root/src/CDelta.Frontend.C/CDelta.Frontend.C.csproj" -getProperty:NETCoreSdkPortableRuntimeIdentifier)"
host="${host%$'\r'}"
test "$(libclang_hosts -p:Configuration=Debug)" = "$host " || { echo "a local build references: $(libclang_hosts -p:Configuration=Debug)"; exit 1; }
release="linux-arm64 linux-x64 osx-arm64 win-x64 "
test "$(libclang_hosts -p:Configuration=Release)" = "$release" || { echo "a release build references: $(libclang_hosts -p:Configuration=Release)"; exit 1; }

precompiled() {
    dotnet msbuild "$root/src/CDelta.Cli/CDelta.Cli.csproj" "$@" -getItem:ProjectReference | grep -c 'CDelta\.Precompiled\.csproj"' || true
}

test "$(precompiled -p:Configuration=Debug)" != 0 || { echo "a local build compiles no assembly ahead of time"; exit 1; }
test "$(precompiled -p:Configuration=Release)" = 0 || { echo "a release build carries native code of one host"; exit 1; }
