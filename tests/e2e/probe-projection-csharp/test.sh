set -euo pipefail

work="$(mktemp -d)"
trap 'rm -rf -- "${work:?}" ../projection-probe/obj ../projection-probe/bin' EXIT

cd ../projection-probe
project=projection-probe.csproj
$CDC project $project --lang csharp --out "$work/Generated"
$CDC project $project --lang csharp --out "$work/Generated" --check
$CDC project $project --lang csharp --out "$work/Generated" --check \
    --target x86_64-windows-gnu --toolchain zig

mkdir "$work/lib"
shared="clang -shared -fPIC -Inative"
$shared -o "$work/lib/libprobe.so" native/probe.c
for namespace in Probe Extra; do
    $shared -o "$work/lib/lib$namespace.shim.so" "$work/Generated/$namespace.shim.c"
done
cd ../probe-projection-csharp

cp Suite.csproj Program.cs "$work"
dotnet build "$work/Suite.csproj" -v quiet -nologo -o "$work/out"
set +e
LD_LIBRARY_PATH="$work/lib" dotnet "$work/out/Suite.dll"
status=$?
set -e
test "$status" = 42
