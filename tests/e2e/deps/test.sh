set -euo pipefail

sdk="$(cd ../../../sdk/CDelta.Sdk/Sdk && pwd)"
case_directory="$PWD"
work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
export XDG_CACHE_HOME="$work/cache"

mkdir "$work/tally-1.0"
cp -r tally/. "$work/tally-1.0/"
tar -czf "$work/tally.tar.gz" -C "$work" tally-1.0

mkdir "$work/app"
cp "$case_directory/Program.csz" "$work/app/"
cat > "$work/app/deps.csproj" <<XML
<Project>

  <Import Project="$sdk/Sdk.props" />

  <PropertyGroup>
    <CToolchain>clang</CToolchain>
  </PropertyGroup>

  <Import Project="$sdk/Sdk.targets" />

</Project>
XML

cd "$work/app"
$CDC add "file://$work/tally.tar.gz" --name tally
$CDC add --system zlib
sed -i 's|<SourceReference Include="tally" |<SourceReference Include="tally" Sources="src/*.c" IncludeDirs="include" |' deps.csproj
$CDC build deps.csproj -o "$work/program"
set +e
"$work/program"
status=$?
set -e
test "$status" = 42

mkdir -p "$work/app/recipes" "$work/summary-1.0"
cat > "$work/summary-1.0/summary.c" <<'END'
#include "tally.h"

long summary(const unsigned char *bytes, size_t length)
{
    tally all = {0};
    tally_add(&all, bytes, length);
    return all.total;
}
END
echo 'long summary(const unsigned char *bytes, unsigned long length);' > "$work/summary-1.0/summary.h"
tar -czf "$work/summary.tar.gz" -C "$work" summary-1.0

mkdir "$work/nested"
cd "$work/nested"
cp "$work/app/deps.csproj" nested.csproj
sed -i '/<ItemGroup>/,/<\/ItemGroup>/d' nested.csproj
tally="$(grep '<SourceReference Include="tally"' "$work/app/deps.csproj")"
$CDC add "file://$work/summary.tar.gz" --name summary
sed -i 's|<SourceReference Include="summary" |<SourceReference Include="summary" Recipe="summary.props" |' nested.csproj
cat > summary.props <<XML
<Project>
  <ItemGroup>
    <CSource Include="summary.c" />
    <CIncludeDir Include="." />
$tally
  </ItemGroup>
</Project>
XML
cat > Program.csz <<'END'
[Import("summary.h")]
static partial class Summary
{
}

static unsafe class Program
{
    static int Main()
    {
        byte* bytes = stackalloc byte[2];
        bytes[0] = 40;
        bytes[1] = 2;
        return (int)Summary.summary(bytes, new CULong(2)).Value;
    }
}
END
$CDC build nested.csproj -o "$work/summed"
set +e
"$work/summed"
status=$?
set -e
test "$status" = 42
