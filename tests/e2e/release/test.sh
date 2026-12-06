set -euo pipefail

root="$(cd ../../.. && pwd)"
packages="${CDELTA_PACKAGES:-$root/artifacts/packages}"
cache="${XDG_CACHE_HOME:-$HOME/.cache}"
mkdir -p "$cache"
work="$(mktemp -d "$cache/cdelta-release.XXXXXX")"
trap 'rm -rf "$work"' EXIT
if command -v cygpath > /dev/null; then
    packages="$(cygpath -m "$packages")"
    work="$(cygpath -m "$work")"
fi
export NUGET_PACKAGES="$work/restored"
export MSBUILDDISABLENODEREUSE=1

tools=("$packages"/CDelta.Cli.*.nupkg)
test "${#tools[@]}" = 1 || { echo "expected one CDelta.Cli package in $packages" >&2; exit 1; }
version="$(basename "${tools[0]}" .nupkg)"
version="${version#CDelta.Cli.}"
test -f "$packages/CDelta.Sdk.$version.nupkg" || { echo "no CDelta.Sdk.$version package in $packages" >&2; exit 1; }

cat > "$work/nuget.config" <<END
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <packageSources>
    <clear />
    <add key="cdelta" value="$packages" />
  </packageSources>
</configuration>
END

dotnet tool install CDelta.Cli --version "$version" --tool-path "$work/tool" --configfile "$work/nuget.config" > "$work/install" 2>&1 || { cat "$work/install"; exit 1; }
cdc="$work/tool/cdc"

mkdir "$work/hello"
cd "$work/hello"
"$cdc" init
grep -q "Sdk=\"CDelta.Sdk/$version\"" hello.csproj || { cat hello.csproj; exit 1; }
cat > Program.cs <<'END'
static unsafe class Program
{
    [DllImport("c")]
    static extern int puts(byte* text);

    static void Main()
    {
        puts("released");
    }
}
END

"$cdc" build hello.csproj > "$work/cdc-build" 2>&1 || { cat "$work/cdc-build"; exit 1; }
test "$(find bin/Debug \( -name hello -o -name hello.exe \) -type f | wc -l)" = 1
test "$("$(find bin/Debug \( -name hello -o -name hello.exe \) -type f)")" = released
rm -rf bin obj

dotnet build > "$work/dotnet-build" 2>&1 || { cat "$work/dotnet-build"; exit 1; }
test "$(find bin/Debug \( -name hello -o -name hello.exe \) -type f | wc -l)" = 1
test "$("$(find bin/Debug \( -name hello -o -name hello.exe \) -type f)")" = released
