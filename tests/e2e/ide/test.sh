set -euo pipefail

root="$(cd ../../.. && pwd)"
if [[ -n "${CDELTA_FULL:-}" ]]; then
    export CDELTA_EDITOR="$root/artifacts/editor/cdelta-editor"
fi
work="$(mktemp -d)"
trap 'exec 7>&- 2>/dev/null || true; rm -rf "$work"' EXIT
export XDG_CACHE_HOME="$work/cache"
sdk="$root/sdk/CDelta.Sdk/Sdk"

mkdir "$work/app"
cd "$work/app"
cat > app.csproj <<END
<Project>
  <Import Project="$sdk/Sdk.props" />
  <Import Project="$sdk/Sdk.targets" />
</Project>
END
printf 'static class Program\n{\n    static int Main() => 0;\n}\n' > Program.cs

mkfifo "$work/in"
$CDC lsp < "$work/in" > "$work/out" &
server=$!
exec 7> "$work/in"

send() {
    local LC_ALL=C
    printf 'Content-Length: %d\r\n\r\n%s' "${#1}" "$1" >&7
}

await() {
    for _ in $(seq 600); do
        test "$(grep -o "$1" "$work/out" | wc -l)" -ge "$2" && return
        read -rt 0.1 <> <(:) || true
    done
    cat "$work/out"
    exit 1
}

uri="file://$work/app/Program.cs"
send '{"jsonrpc":"2.0","id":1,"method":"initialize","params":{}}'
await '"textDocumentSync"' 1
send "{\"jsonrpc\":\"2.0\",\"method\":\"textDocument/didOpen\",\"params\":{\"textDocument\":{\"uri\":\"$uri\",\"text\":\"static class Program { static int Main() { object boxed = 1; return 0; } }\"}}}"
await '"code":"CD1' 1
send "{\"jsonrpc\":\"2.0\",\"method\":\"textDocument/didChange\",\"params\":{\"textDocument\":{\"uri\":\"$uri\"},\"contentChanges\":[{\"text\":\"static class Program { static int Main() => 0; }\"}]}}"
await '"diagnostics":\[\]' 1
send "{\"jsonrpc\":\"2.0\",\"method\":\"textDocument/didChange\",\"params\":{\"textDocument\":{\"uri\":\"$uri\"},\"contentChanges\":[{\"text\":\"static class Program { static int Main() => missing; }\"}]}}"
await '"code":"CS0103"' 1
mkdir "$work/plain" "$work/dotnet"
printf '<Project Sdk="Microsoft.NET.Sdk" />\n' > "$work/dotnet/dotnet.csproj"
send "{\"jsonrpc\":\"2.0\",\"method\":\"textDocument/didOpen\",\"params\":{\"textDocument\":{\"uri\":\"file://$work/dotnet/Other.cs\",\"text\":\"static class Other { int x = ; }\"}}}"
send "{\"jsonrpc\":\"2.0\",\"method\":\"textDocument/didOpen\",\"params\":{\"textDocument\":{\"uri\":\"file://$work/plain/Loose.cs\",\"text\":\"static class Loose { static void Main() { Console.WriteLine(); } }\"}}}"
await '"code":"CS0103"' 2
send "{\"jsonrpc\":\"2.0\",\"method\":\"textDocument/didChange\",\"params\":{\"textDocument\":{\"uri\":\"file://$work/plain/Loose.cs\"},\"contentChanges\":[{\"text\":\"using Std; static class Loose { static void Main() { Console.WriteLine(); } }\"}]}}"
await "\"uri\":\"file://$work/plain/Loose.cs\",\"diagnostics\":\[\]" 1
reply() {
    python3 -I - "$work/out" "$1" <<'PY'
import json
import sys

data = open(sys.argv[1], "rb").read()
while data:
    header, _, rest = data.partition(b"\r\n\r\n")
    length = int(header.split(b":")[1])
    message = json.loads(rest[:length])
    data = rest[length:]
    if message.get("id") == int(sys.argv[2]):
        print(json.dumps(message, separators=(",", ":")))
PY
}

has() {
    reply "$1" | grep -q "$2" || { echo "missing $2 in reply $1"; reply "$1" | cut -c1-2000; exit 1; }
}

lacks() {
    ! reply "$1" | grep -q "$2" || { echo "unexpected $2 in reply $1"; exit 1; }
}

edit_loose() {
    local method=didChange
    if [[ ! -e "$work/plain/$1.cs" ]]; then
        method=didOpen
        : > "$work/plain/$1.cs"
    fi
    if [[ "$method" == didOpen ]]; then
        send "{\"jsonrpc\":\"2.0\",\"method\":\"textDocument/didOpen\",\"params\":{\"textDocument\":{\"uri\":\"file://$work/plain/$1.cs\",\"text\":\"$2\"}}}"
    else
        send "{\"jsonrpc\":\"2.0\",\"method\":\"textDocument/didChange\",\"params\":{\"textDocument\":{\"uri\":\"file://$work/plain/$1.cs\"},\"contentChanges\":[{\"text\":\"$2\"}]}}"
    fi
}

ask() {
    send "{\"jsonrpc\":\"2.0\",\"id\":$1,\"method\":\"$2\",\"params\":{\"textDocument\":{\"uri\":\"file://$work/plain/$3.cs\"},\"position\":{\"line\":0,\"character\":$4}}}"
    await "\"id\":$1," 1
}

before='using Std; static class Probe { static void Main() { '
after=' } }'

edit_loose Probe "${before}Console.${after}"
ask 10 textDocument/completion Probe $((${#before} + 8))
has 10 '"label":"WriteLine"'

edit_loose Probe "${before}Enumer${after}"
ask 11 textDocument/completion Probe $((${#before} + 6))
has 11 '"items":\[{'
lacks 11 '"label":"Enumerable"'

edit_loose Probe "${before}System.${after}"
ask 12 textDocument/completion Probe $((${#before} + 7))
has 12 '"label":"Math"'
lacks 12 '"label":"Console"'

edit_loose Probe "${before}Std.${after}"
ask 13 textDocument/completion Probe $((${#before} + 4))
has 13 '"label":"Console"'

edit_loose Probe "${before}Console.WriteLine();${after}"
ask 14 textDocument/hover Probe $((${#before} + 10))
has 14 'Console.WriteLine()'
has 14 'Writes a newline to standard output'

edit_loose Probe "${before}Console.WriteLine(${after}"
ask 20 textDocument/signatureHelp Probe $((${#before} + 18))
has 20 '"label":"void Console.WriteLine()"'
has 20 '"label":"void Console.WriteLine(ReadOnlySpan<byte> value)"'

list_before='using Std; static class Probe { static int Twice(int value) => value; static void Main() { var list = new List<int>(); '
list_source="${list_before}list.Add(1); Twice(1); Twice(2); int top = Math.Max(1, 2); } }"
edit_loose Probe "$list_source"
ask 21 textDocument/definition Probe $((${#list_before} + 8))
has 21 '"uri":"file://[^"]*/lib/std/Collections/List.cs"'
has 21 '"range":{"start":{"line":33,'

twice=$((${#list_before} + 18))
ask 22 textDocument/definition Probe $twice
has 22 "\"uri\":\"file://$work/plain/Probe.cs\""
has 22 '"start":{"line":0,"character":43}'

send "{\"jsonrpc\":\"2.0\",\"id\":23,\"method\":\"textDocument/references\",\"params\":{\"textDocument\":{\"uri\":\"file://$work/plain/Probe.cs\"},\"position\":{\"line\":0,\"character\":$twice},\"context\":{\"includeDeclaration\":true}}}"
await '"id":23,' 1
test "$(reply 23 | grep -o 'Probe.cs' | wc -l)" -eq 3 || { reply 23; exit 1; }

ask 24 textDocument/definition Probe $((${#list_before} + 51))
has 24 '"result":\[\]'

ask 25 textDocument/documentHighlight Probe $twice
test "$(reply 25 | grep -o '"range"' | wc -l)" -eq 3 || { reply 25; exit 1; }

rename() {
    send "{\"jsonrpc\":\"2.0\",\"id\":$1,\"method\":\"textDocument/rename\",\"params\":{\"textDocument\":{\"uri\":\"file://$work/plain/Probe.cs\"},\"position\":{\"line\":0,\"character\":$2},\"newName\":\"$3\"}}"
    await "\"id\":$1," 1
}

rename 26 $twice Double
test "$(reply 26 | grep -o '"newText"' | wc -l)" -eq 3 || { reply 26; exit 1; }
rename 27 $((${#list_before} + 8)) Append
has 27 '"error":{"code":-32803,"message":"[^"]*outside this package'
rename 28 $((${#list_before} + 51)) Largest
has 28 '"error":{"code":-32803'

edit_loose Probe "static class Probe { static void M(CDelta.IAllocator allocator) { } }"
ask 16 textDocument/hover Probe 45
has 16 'allocation failure is an error value'

edit_loose Probe "static class Probe { static int M() => System.Runtime.CompilerServices.Unsafe.SizeOf<int>(); }"
ask 17 textDocument/hover Probe 81
has 17 'Returns the size of'

send "{\"jsonrpc\":\"2.0\",\"id\":15,\"method\":\"completionItem/resolve\",\"params\":$(reply 10 | python3 -I -c 'import json,sys; print(json.dumps(json.load(sys.stdin)["result"]["items"][0], separators=(",", ":")))')}"
await '"id":15,' 1
printf 'static class Hooks\n{\n    [CompilationHook]\n    static void Check(Compilation compilation, DiagnosticOutput diagnostics) => diagnostics.Report("AP0001"u8, Severity.Warning, default, "seen by the hook"u8);\n}\n' > Hooks.cs
send "{\"jsonrpc\":\"2.0\",\"method\":\"textDocument/didOpen\",\"params\":{\"textDocument\":{\"uri\":\"file://$work/app/Hooks.cs\",\"text\":\"static class Hooks { [CompilationHook] static void Check(Compilation compilation, DiagnosticOutput diagnostics) => diagnostics.Report(\\\"AP0001\\\"u8, Severity.Warning, default, \\\"seen by the hook\\\"u8); }\"}}}"
send "{\"jsonrpc\":\"2.0\",\"method\":\"textDocument/didChange\",\"params\":{\"textDocument\":{\"uri\":\"$uri\"},\"contentChanges\":[{\"text\":\"static class Program { static int Main() => 0; }\"}]}}"
await 'seen by the hook' 1
! grep -q 'dotnet/Other.cs' "$work/out" || { cat "$work/out"; exit 1; }
send '{"jsonrpc":"2.0","id":2,"method":"shutdown"}'
await '"id":2' 1
send '{"jsonrpc":"2.0","method":"exit"}'
wait "$server"
