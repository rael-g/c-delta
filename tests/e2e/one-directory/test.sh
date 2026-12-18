set -euo pipefail

work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
sdk="$(cd ../../../sdk/CDelta.Sdk/Sdk && pwd)"
tree="$work/tree"
warm_zig="${XDG_CACHE_HOME:-$HOME/.cache}/cdelta/zig"
empty="$work/empty"
export HOME="$empty/home"
export XDG_CACHE_HOME="$empty/xdg"
export XDG_DATA_HOME="$empty/data"
export XDG_CONFIG_HOME="$empty/config"
export TMPDIR="$work/tmp"
export DOTNET_CLI_TELEMETRY_OPTOUT=1
export DOTNET_NOLOGO=1
export MSBUILDDISABLENODEREUSE=1
unset CDELTA_CACHE_DIR NUGET_PACKAGES
mkdir -p "$HOME" "$XDG_CACHE_HOME" "$XDG_DATA_HOME" "$XDG_CONFIG_HOME" "$TMPDIR" "$tree/lib/native" "$tree/app"

cat > "$tree/Directory.Build.props" <<'END'
<Project>
  <PropertyGroup>
    <UseArtifactsOutput>true</UseArtifactsOutput>
    <ArtifactsPath>$(MSBuildThisFileDirectory)build</ArtifactsPath>
    <RestorePackagesPath>$(MSBuildThisFileDirectory)build/packages</RestorePackagesPath>
    <CDeltaCacheDir>$(MSBuildThisFileDirectory)build/cache</CDeltaCacheDir>
    <CToolchain>zig</CToolchain>
  </PropertyGroup>
</Project>
END

cat > "$tree/lib/lib.csproj" <<END
<Project>
  <Import Project="$sdk/Sdk.props" />
  <PropertyGroup>
    <OutputType>Library</OutputType>
  </PropertyGroup>
  <ItemGroup>
    <CSource Include="native/twice.c" />
    <CIncludeDir Include="native" />
  </ItemGroup>
  <Import Project="$sdk/Sdk.targets" />
</Project>
END
printf '#ifndef TWICE_H\n#define TWICE_H\nint twice(int value);\n#endif\n' > "$tree/lib/native/twice.h"
printf '#include "twice.h"\nint twice(int value) { return value * 2; }\n' > "$tree/lib/native/twice.c"
cat > "$tree/lib/Numbers.csz" <<'END'
using CDelta;
using Std;
using static CDelta.Intrinsics;

namespace Lib;

[Import("twice.h")]
static partial class Native
{
}

public static unsafe class Numbers
{
    public struct Table
    {
        public int* Items;
        public int Length;
    }

    public static readonly Table Built = Build();

    static Table Build()
    {
        int* local = stackalloc int[4];
        var items = new Span<int>(local, 4);
        for (int i = 0; i < items.Length; i++)
        {
            items[i] = i * 3;
        }

        Span<int> kept = Mem.Dupe<int>(Builtin.ComptimeAllocator, items);
        fixed (int* start = kept)
        {
            return new Table { Items = start, Length = kept.Length };
        }
    }

    public static int Double(int value) => Native.twice(value);

    public static int Last() => Built.Items[Built.Length - 1];
}
END

cat > "$tree/app/app.csproj" <<END
<Project>
  <Import Project="$sdk/Sdk.props" />
  <PropertyGroup>
    <OutputType>Exe</OutputType>
  </PropertyGroup>
  <ItemGroup>
    <ProjectReference Include="../lib/lib.csproj" />
  </ItemGroup>
  <Import Project="$sdk/Sdk.targets" />
</Project>
END
cat > "$tree/app/Program.csz" <<'END'
using Lib;

static class Program
{
    static int Main() => Numbers.Double(Numbers.Last()) == 18 ? 7 : 1;

    [Test]
    static void Doubles()
    {
        if (Numbers.Double(21) != 42) throw Panic("wrong answer"u8);
    }
}
END

outside_build() { (cd "$tree" && find . -mindepth 1 -not -path './build' -not -path './build/*' | LC_ALL=C sort); }
outside_build > "$work/sources"
build="$tree/build"

seed_zig() {
    if [[ -d "$warm_zig" ]]; then
        mkdir -p "$build/cache"
        cp -r --reflink=auto "$warm_zig" "$build/cache/zig"
    fi
}

cd "$tree/app"
seed_zig
dotnet build > "$work/log" 2>&1 || { cat "$work/log"; exit 1; }
output="$(echo "$build"/bin/app/debug_*/)"
test -x "$output/app"
test -d "$build/cache/verdicts"
test -d "$build/cache/objects"
test -d "$build/obj/app/cdelta/packages/lib"

set +e
dotnet run --no-build > "$work/log" 2>&1
status=$?
set -e
test "$status" = 7 || { cat "$work/log"; exit 1; }

dotnet test --no-build > "$work/log" 2>&1 || { cat "$work/log"; exit 1; }
grep -q '1 passed, 0 failed' "$work/log" || { cat "$work/log"; exit 1; }

set +e
$CDC run app.csproj > "$work/log" 2>&1
status=$?
set -e
test "$status" = 7 || { cat "$work/log"; exit 1; }
$CDC test app.csproj > "$work/log" 2>&1 || { cat "$work/log"; exit 1; }
grep -q '1 passed, 0 failed' "$work/log" || { cat "$work/log"; exit 1; }
$CDC publish app.csproj --target x86_64-linux-gnu -o "$work/published" > "$work/log" 2>&1 || { cat "$work/log"; exit 1; }
test -x "$work/published/app"
$CDC publish app.csproj --target x86_64-linux-gnu > "$work/log" 2>&1 || { cat "$work/log"; exit 1; }
ls "$build"/bin/app/release_*/app-*.tar.gz > /dev/null
test -d "$build/obj/app/cdelta/publish"

$CDC cache > "$work/listing"
grep -q '^user verdicts: [1-9]' "$work/listing" || { cat "$work/listing"; exit 1; }
grep -q '^user objects: [1-9]' "$work/listing" || { cat "$work/listing"; exit 1; }
grep -q '^user zig: [1-9]' "$work/listing" || { cat "$work/listing"; exit 1; }
grep -q '^user comptime: [1-9]' "$work/listing" || { cat "$work/listing"; exit 1; }
test -d "$build/cache/zig"
test -d "$build/cache/comptime"
grep -q "\"$build/packages\"" "$build/obj/app/project.assets.json"

outside_build | diff "$work/sources" - || { echo "something besides the sources outside build/"; exit 1; }

test ! -e "$XDG_CACHE_HOME/cdelta"
test ! -e "$XDG_CACHE_HOME/zig"
test ! -e "$HOME/.cache"
test -z "$(ls -A "$XDG_CACHE_HOME")"

# What dotnet itself writes under the temporary HOME: its first-run sentinel and
# telemetry state (.dotnet), the NuGet user configuration and plugin cache (.nuget),
# and its local data (.local/share/NuGet). Nothing of cdc or zig may be there.
unexpected="$(cd "$HOME" && find . -mindepth 1 -maxdepth 1 \
    -not -name .dotnet -not -name .nuget -not -name .local -not -name .templateengine | sed 's|^\./||')"
test -z "$unexpected" || { echo "written under HOME: $unexpected"; exit 1; }
test -z "$(find "$empty" \( -iname '*cdelta*' -o -iname '*zig*' \) | head -1)"
test -z "$(find "$empty" -type d -path '*/.nuget/packages/*' | head -1)"

rm -rf "$build"
cd "$tree/app"
seed_zig
dotnet build > "$work/log" 2>&1 || { cat "$work/log"; exit 1; }
set +e
dotnet run --no-build > "$work/log" 2>&1
status=$?
set -e
test "$status" = 7 || { cat "$work/log"; exit 1; }
outside_build | diff "$work/sources" -
