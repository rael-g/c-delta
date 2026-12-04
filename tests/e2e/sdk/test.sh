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
