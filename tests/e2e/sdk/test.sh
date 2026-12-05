set -euo pipefail

packages="$(cd ../../.. && pwd)/artifacts/packages"
cache="${XDG_CACHE_HOME:-$HOME/.cache}"
mkdir -p "$cache"
work="$(mktemp -d "$cache/cdelta-sdk.XXXXXX")"
trap 'rm -rf "$work"' EXIT
export NUGET_PACKAGES="$work/restored"
export MSBUILDDISABLENODEREUSE=1

cat > "$work/nuget.config" <<END
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <packageSources>
    <clear />
    <add key="cdelta" value="$packages" />
  </packageSources>
</configuration>
END

mkdir "$work/my-app"
cd "$work/my-app"
$CDC init
cat > Program.cs <<'END'
static class Program
{
    static int Main() => 7;

    [Test]
    static void Holds()
    {
    }
}
END

dotnet build > "$work/build" 2>&1 || { cat "$work/build"; exit 1; }
test -n "$(find bin/Debug -name my-app -type f)"
test -f packages.lock.json
dotnet restore --locked-mode > "$work/locked" 2>&1 || { cat "$work/locked"; exit 1; }

set +e
dotnet run > "$work/run" 2>&1
status=$?
set -e
test "$status" = 7 || { cat "$work/run"; exit 1; }

dotnet test > "$work/test" 2>&1 || { cat "$work/test"; exit 1; }
grep -q '1 passed, 0 failed' "$work/test" || { cat "$work/test"; exit 1; }

dotnet build -c Release > "$work/release" 2>&1 || { cat "$work/release"; exit 1; }
test -n "$(find bin/Release -name my-app -type f)"

echo 'static class Program { static void Main() { object boxed = 1; } }' > Program.cs
set +e
dotnet build > "$work/rejected" 2>&1
status=$?
set -e
test "$status" != 0
grep -q 'error CD1' "$work/rejected" || { cat "$work/rejected"; exit 1; }

echo 'static class Program { static void Main() { } }' > Program.cs
dotnet msbuild -t:Compile -p:DesignTimeBuild=true -p:SkipCompilerExecution=true -p:ProvideCommandLineArgs=true -getItem:CscCommandLineArgs > "$work/design" 2>&1 || { cat "$work/design"; exit 1; }
grep -q 'CDelta.Frontend.CSharp.Rules.dll' "$work/design" || { cat "$work/design"; exit 1; }

dotnet tool install CDelta.Cli --tool-path "$work/tool" --configfile "$work/nuget.config" > "$work/tool-install" 2>&1 || { cat "$work/tool-install"; exit 1; }
mkdir "$work/by-tool"
cd "$work/by-tool"
printf 'static class Program { static int Main() => 3; }\n' > one.cs
"$work/tool/cdc" build one.cs -o "$work/by-tool/one" > "$work/tool-build" 2>&1 || { cat "$work/tool-build"; exit 1; }
set +e
"$work/by-tool/one"
status=$?
set -e
test "$status" = 3

version="$(sed -n 's/.*Sdk="CDelta.Sdk\/\([^"]*\)".*/\1/p' "$work/my-app/my-app.csproj")"
package() {
    mkdir -p "$work/$1"
    cat > "$work/$1/$1.csproj" <<END
<Project Sdk="CDelta.Sdk/$version">
  <PropertyGroup>
    <OutputType>$2</OutputType>
    <PackageId>$3</PackageId>
    <Version>1.0.0</Version>
  </PropertyGroup>
  <ItemGroup>
$4
  </ItemGroup>
</Project>
END
}

packs() {
    dotnet pack -o "$work/feed" > "$work/pack" 2>&1 || { cat "$work/pack"; exit 1; }
}

sed -i "s|<clear />|&<add key=\"local\" value=\"$work/feed\" />|" "$work/nuget.config"
mkdir -p "$work/feed"

package base Library Sample.Base '    <CSource Include="native/seven.c" />
    <CIncludeDir Include="native" />'
mkdir "$work/base/native"
echo 'int seven(void);' > "$work/base/native/seven.h"
printf '#include "seven.h"\nint seven(void) { return 7; }\n' > "$work/base/native/seven.c"
cat > "$work/base/Base.cs" <<'END'
namespace Sample;

[Import("seven.h")]
static partial class Native
{
}

public static class Base
{
    public static int Seven() => Native.seven();
}
END
cd "$work/base"
packs

package middle Library Sample.Middle '    <PackageReference Include="Sample.Base" Version="1.0.0" />'
echo 'namespace Sample; public static class Middle { public static int Twice() => Base.Seven() * 2; }' > "$work/middle/Middle.cs"
cd "$work/middle"
packs

package consumer Exe Sample.Consumer '    <PackageReference Include="Sample.Middle" Version="1.0.0" />'
echo 'static class Program { static int Main() => Sample.Middle.Twice(); }' > "$work/consumer/Program.cs"
cd "$work/consumer"
set +e
dotnet run > "$work/consumed" 2>&1
status=$?
set -e
test "$status" = 14 || { cat "$work/consumed"; exit 1; }

package data Library Sample.Data ''
echo 'abcd' > "$work/data/letters.txt"
echo 'using static CDelta.Intrinsics; namespace Sample; public static class Letters { public static int Count() => Embed("letters.txt").Length; }' > "$work/data/Letters.cs"

package reader Exe Sample.Reader '    <ProjectReference Include="../data/data.csproj" />'
echo 'static class Program { static int Main() => Sample.Letters.Count(); }' > "$work/reader/Program.cs"
cd "$work/reader"
set +e
dotnet run > "$work/read" 2>&1
status=$?
set -e
test "$status" = 5 || { cat "$work/read"; exit 1; }

cd "$work/data"
packs
unzip -l "$work/feed/Sample.Data.1.0.0.nupkg" > "$work/data.listing"
grep -qE "cdelta/+letters\.txt" "$work/data.listing"

package packaged Exe Sample.Packaged '    <PackageReference Include="Sample.Data" Version="1.0.0" />'
echo 'static class Program { static int Main() => Sample.Letters.Count(); }' > "$work/packaged/Program.cs"
cd "$work/packaged"
set +e
dotnet run > "$work/packaged.log" 2>&1
status=$?
set -e
test "$status" = 5 || { cat "$work/packaged.log"; exit 1; }

package lower Library Sample.Lower ''
echo 'namespace Sample; public static class Lower { public static int Eight() => 8; }' > "$work/lower/Lower.cs"
cd "$work/lower"
packs

package upper Library Sample.Upper '    <ProjectReference Include="../lower/lower.csproj" Linkage="Static" />'
echo 'namespace Sample; public static class Upper { public static int Nine() => Lower.Eight() + 1; }' > "$work/upper/Upper.cs"
cd "$work/upper"
packs

package above Exe Sample.Above '    <PackageReference Include="Sample.Upper" Version="1.0.0" />'
echo 'static class Program { static int Main() => Sample.Upper.Nine(); }' > "$work/above/Program.cs"
cd "$work/above"
set +e
dotnet run > "$work/above.log" 2>&1
status=$?
set -e
test "$status" = 9 || { cat "$work/above.log"; exit 1; }
unzip -p "$work/feed/Sample.Upper.1.0.0.nupkg" cdelta/upper.csproj > "$work/upper.csproj"
grep -q '<PackageReference Include="Sample.Lower" Version="1.0.0" Linkage="Static" />' "$work/upper.csproj"

dotnet new classlib -o "$work/foreign" -n Sample.Foreign > /dev/null
cd "$work/foreign"
dotnet pack -o "$work/feed" > "$work/foreign.log" 2>&1 || { cat "$work/foreign.log"; exit 1; }

package mixed Exe Sample.Mixed '    <PackageReference Include="Sample.Foreign" Version="1.0.0" />'
echo 'static class Program { static int Main() => 0; }' > "$work/mixed/Program.cs"
cd "$work/mixed"
set +e
dotnet build > "$work/mixed.log" 2>&1
status=$?
set -e
test "$status" != 0 || { cat "$work/mixed.log"; exit 1; }
grep -q 'error CD0001' "$work/mixed.log" || { cat "$work/mixed.log"; exit 1; }

package outside Library Sample.Outside '    <CSource Include="../base/native/seven.c" />'
cd "$work/outside"
set +e
dotnet pack -o "$work/feed" > "$work/pack" 2>&1
status=$?
set -e
test "$status" != 0
grep -q 'error CD0001' "$work/pack" || { cat "$work/pack"; exit 1; }

cd "$work/my-app"
defines() {
    dotnet msbuild -getProperty:DefineConstants "$@" | tr ';' '\n'
}
defines -p:CDeltaTarget=aarch64-windows-gnu > "$work/symbols"
for symbol in ARCH_AARCH64 OS_WINDOWS ABI_GNU LINK_LIBC MODE_DEBUG; do
    grep -qx "$symbol" "$work/symbols" || { cat "$work/symbols"; exit 1; }
done
defines -p:CDeltaTarget=thumbv7em-none-eabihf > "$work/symbols"
grep -qx ARCH_ARM "$work/symbols"
grep -qx OS_FREESTANDING "$work/symbols"
! grep -qE '^(LINK_LIBC|ABI_.*|OS_LINUX)$' "$work/symbols"
