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

if [[ -n "${CDELTA_PACKAGES:-}" || -n "${CDELTA_FULL:-}" ]]; then
    package_root="$(dirname "$(find "$work/tool/.store" -name cdc.dll | head -n 1)")"
    test -n "$package_root" || { echo "no cdc.dll in the installed tool" >&2; exit 1; }
    editor_files=("$package_root"/editor/cdelta-editor*)
    test -e "${editor_files[0]}" || { echo "no cdelta-editor beside cdc" >&2; exit 1; }
    test -f "$package_root/editor/System.Private.CoreLib.dll" || { echo "cdelta-editor is not self-contained" >&2; exit 1; }
    test -s "$package_root/lib/corelib/CDelta.Corelib.xml" || { echo "no corelib documentation in the package" >&2; exit 1; }
    test "$("$cdc" cmake)" = "$package_root/lib/cmake/CDelta" || { echo "cdc cmake does not name the CMake package" >&2; exit 1; }
    test -f "$package_root/lib/cmake/CDelta/CDeltaConfig.cmake" || { echo "no CMake package in the package" >&2; exit 1; }

    if [[ -n "${CDELTA_PACKAGES:-}" ]]; then
        for host in linux-x64 linux-arm64 win-x64 osx-arm64; do
            natives=("$package_root/runtimes/$host/native/"*clang*)
            test -e "${natives[0]}" || { echo "no libclang for $host in the release package" >&2; exit 1; }
        done
    fi

    mkdir "$work/lsp"
    mkfifo "$work/lsp/in"
    "$cdc" lsp < "$work/lsp/in" > "$work/lsp/out" &
    server=$!
    exec 7> "$work/lsp/in"
    send() {
        local LC_ALL=C
        printf 'Content-Length: %d\r\n\r\n%s' "${#1}" "$1" >&7
    }
    source_text='using Std; static class Probe { static void Main() { Console. } }'
    uri="file://$work/lsp/Probe.csz"
    send '{"jsonrpc":"2.0","id":1,"method":"initialize","params":{}}'
    send "{\"jsonrpc\":\"2.0\",\"method\":\"textDocument/didOpen\",\"params\":{\"textDocument\":{\"uri\":\"$uri\",\"text\":\"$source_text\"}}}"
    after_member="${source_text#*Console.}"
    column=$((${#source_text} - ${#after_member}))
    send "{\"jsonrpc\":\"2.0\",\"id\":2,\"method\":\"textDocument/completion\",\"params\":{\"textDocument\":{\"uri\":\"$uri\"},\"position\":{\"line\":0,\"character\":$column}}}"
    for _ in $(seq 600); do
        grep -q '"id":2,' "$work/lsp/out" && break
        read -rt 0.1 <> <(:) || true
    done
    grep -q '"label":"WriteLine"' "$work/lsp/out" || { cat "$work/lsp/out"; exit 1; }
    send '{"jsonrpc":"2.0","id":3,"method":"shutdown"}'
    send '{"jsonrpc":"2.0","method":"exit"}'
    wait "$server"
    exec 7>&-
fi

mkdir "$work/hello"
cd "$work/hello"
"$cdc" init
grep -q "Sdk=\"CDelta.Sdk/$version\"" hello.csproj || { cat hello.csproj; exit 1; }
cat > Program.csz <<'END'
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
