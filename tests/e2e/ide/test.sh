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
printf 'static class Program\n{\n    static int Main() => 0;\n}\n' > Program.csz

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

uri="file://$work/app/Program.csz"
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
send "{\"jsonrpc\":\"2.0\",\"method\":\"textDocument/didOpen\",\"params\":{\"textDocument\":{\"uri\":\"file://$work/plain/Loose.csz\",\"text\":\"static class Loose { static void Main() { Console.WriteLine(); } }\"}}}"
await '"code":"CS0103"' 2
send "{\"jsonrpc\":\"2.0\",\"method\":\"textDocument/didChange\",\"params\":{\"textDocument\":{\"uri\":\"file://$work/plain/Loose.csz\"},\"contentChanges\":[{\"text\":\"using Std; static class Loose { static void Main() { Console.WriteLine(); } }\"}]}}"
await "\"uri\":\"file://$work/plain/Loose.csz\",\"diagnostics\":\[\]" 1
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
    if [[ ! -e "$work/plain/$1.csz" ]]; then
        method=didOpen
        : > "$work/plain/$1.csz"
    fi
    if [[ "$method" == didOpen ]]; then
        send "{\"jsonrpc\":\"2.0\",\"method\":\"textDocument/didOpen\",\"params\":{\"textDocument\":{\"uri\":\"file://$work/plain/$1.csz\",\"text\":\"$2\"}}}"
    else
        send "{\"jsonrpc\":\"2.0\",\"method\":\"textDocument/didChange\",\"params\":{\"textDocument\":{\"uri\":\"file://$work/plain/$1.csz\"},\"contentChanges\":[{\"text\":\"$2\"}]}}"
    fi
}

ask() {
    send "{\"jsonrpc\":\"2.0\",\"id\":$1,\"method\":\"$2\",\"params\":{\"textDocument\":{\"uri\":\"file://$work/plain/$3.csz\"},\"position\":{\"line\":0,\"character\":$4}}}"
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
has 21 '"uri":"file://[^"]*/lib/std/Collections/List.csz"'
has 21 '"range":{"start":{"line":33,'

twice=$((${#list_before} + 18))
ask 22 textDocument/definition Probe $twice
has 22 "\"uri\":\"file://$work/plain/Probe.csz\""
has 22 '"start":{"line":0,"character":43}'

send "{\"jsonrpc\":\"2.0\",\"id\":23,\"method\":\"textDocument/references\",\"params\":{\"textDocument\":{\"uri\":\"file://$work/plain/Probe.csz\"},\"position\":{\"line\":0,\"character\":$twice},\"context\":{\"includeDeclaration\":true}}}"
await '"id":23,' 1
test "$(reply 23 | grep -o 'Probe.csz' | wc -l)" -eq 3 || { reply 23; exit 1; }

ask 24 textDocument/definition Probe $((${#list_before} + 51))
has 24 '"result":\[\]'

ask 25 textDocument/documentHighlight Probe $twice
test "$(reply 25 | grep -o '"range"' | wc -l)" -eq 3 || { reply 25; exit 1; }

rename() {
    send "{\"jsonrpc\":\"2.0\",\"id\":$1,\"method\":\"textDocument/rename\",\"params\":{\"textDocument\":{\"uri\":\"file://$work/plain/Probe.csz\"},\"position\":{\"line\":0,\"character\":$2},\"newName\":\"$3\"}}"
    await "\"id\":$1," 1
}

rename 26 $twice Double
test "$(reply 26 | grep -o '"newText"' | wc -l)" -eq 3 || { reply 26; exit 1; }
rename 27 $((${#list_before} + 8)) Append
has 27 '"error":{"code":-32803,"message":"[^"]*outside this package'
rename 28 $((${#list_before} + 51)) Largest
has 28 '"error":{"code":-32803'

cat > "$work/apply.py" <<'PY'
import json
import sys

data = open(sys.argv[1], "rb").read()
found = None
while data:
    header, _, rest = data.partition(b"\r\n\r\n")
    length = int(header.split(b":")[1])
    message = json.loads(rest[:length])
    data = rest[length:]
    if message.get("id") == int(sys.argv[2]):
        found = message["result"]
text = open(sys.argv[3], encoding="utf-8").read()
edits = found if isinstance(found, list) else next(iter(found["edit"]["changes"].values()))
lines = text.split("\n")
starts = [sum(len(line) + 1 for line in lines[:index]) for index in range(len(lines))]


def offset(position):
    return starts[position["line"]] + position["character"]


for edit in sorted(edits, key=lambda item: offset(item["range"]["start"]), reverse=True):
    text = text[: offset(edit["range"]["start"])] + edit["newText"] + text[offset(edit["range"]["end"]) :]
print(json.dumps(text) if len(sys.argv) > 4 else text, end="")
PY

printf 'root = true\n[*.csz]\nindent_size = 2\n' > "$work/plain/.editorconfig"
messy='static class Fmt\n{\nstatic int Add(int a,int b)\n{\nreturn a+b;\n}\n}\n'
edit_loose Fmt "$messy"
printf "$messy" > "$work/plain/Fmt.csz"
send "{\"jsonrpc\":\"2.0\",\"id\":30,\"method\":\"textDocument/formatting\",\"params\":{\"textDocument\":{\"uri\":\"file://$work/plain/Fmt.csz\"},\"options\":{\"tabSize\":4,\"insertSpaces\":true}}}"
await '"id":30,' 1
python3 -I "$work/apply.py" "$work/out" 30 "$work/plain/Fmt.csz" > "$work/formatted-by-editor"
grep -q '^  static int Add(int a, int b)$' "$work/formatted-by-editor" || { cat "$work/formatted-by-editor"; exit 1; }
! $CDC fmt --check "$work/plain/Fmt.csz" > /dev/null || { echo "cdc fmt --check accepted unformatted text"; exit 1; }
$CDC fmt "$work/plain/Fmt.csz" > /dev/null
cmp "$work/formatted-by-editor" "$work/plain/Fmt.csz" || { echo "cdc fmt and the editor format differently"; exit 1; }
$CDC fmt --check "$work/plain/Fmt.csz" > /dev/null

send "{\"jsonrpc\":\"2.0\",\"id\":31,\"method\":\"textDocument/rangeFormatting\",\"params\":{\"textDocument\":{\"uri\":\"file://$work/plain/Fmt.csz\"},\"range\":{\"start\":{\"line\":0,\"character\":0},\"end\":{\"line\":1,\"character\":1}},\"options\":{\"tabSize\":4,\"insertSpaces\":true}}}"
await '"id":31,' 1
has 31 '"result":\['
send "{\"jsonrpc\":\"2.0\",\"id\":32,\"method\":\"textDocument/onTypeFormatting\",\"params\":{\"textDocument\":{\"uri\":\"file://$work/plain/Fmt.csz\"},\"position\":{\"line\":4,\"character\":17},\"ch\":\";\",\"options\":{\"tabSize\":4,\"insertSpaces\":true}}}"
await '"id":32,' 1
has 32 '"result":\['

fix_head='static class Fix { static void Main() { '
edit_loose Fix "${fix_head}Console.WriteLine(); } }"
await "\"uri\":\"file://$work/plain/Fix.csz\",\"diagnostics\":\[{" 1
send "{\"jsonrpc\":\"2.0\",\"id\":33,\"method\":\"textDocument/codeAction\",\"params\":{\"textDocument\":{\"uri\":\"file://$work/plain/Fix.csz\"},\"range\":{\"start\":{\"line\":0,\"character\":$((${#fix_head} + 2))},\"end\":{\"line\":0,\"character\":$((${#fix_head} + 2))}},\"context\":{\"diagnostics\":[]}}}"
await '"id":33,' 1
has 33 '"title":"using Std;"'
lacks 33 "Generate class"
send "{\"jsonrpc\":\"2.0\",\"id\":34,\"method\":\"codeAction/resolve\",\"params\":$(reply 33 | python3 -I -c 'import json,sys; print(json.dumps(next(item for item in json.load(sys.stdin)["result"] if item["title"] == "using Std;"), separators=(",", ":")))')}"
await '"id":34,' 1
has 34 '"newText":"using Std;'
printf '%s' "${fix_head}Console.WriteLine(); } }" > "$work/plain/Fix.csz"
send "{\"jsonrpc\":\"2.0\",\"method\":\"textDocument/didChange\",\"params\":{\"textDocument\":{\"uri\":\"file://$work/plain/Fix.csz\"},\"contentChanges\":[{\"text\":$(python3 -I "$work/apply.py" "$work/out" 34 "$work/plain/Fix.csz" json)}]}}"
await "\"uri\":\"file://$work/plain/Fix.csz\",\"diagnostics\":\[\]" 1

edit_loose Probe "static class Probe { static void M(CDelta.IAllocator allocator) { } }"
ask 16 textDocument/hover Probe 45
has 16 'allocation failure is an error value'

edit_loose Probe "static class Probe { static int M() => System.Runtime.CompilerServices.Unsafe.SizeOf<int>(); }"
ask 17 textDocument/hover Probe 81
has 17 'Returns the size of'

send "{\"jsonrpc\":\"2.0\",\"id\":15,\"method\":\"completionItem/resolve\",\"params\":$(reply 10 | python3 -I -c 'import json,sys; print(json.dumps(json.load(sys.stdin)["result"]["items"][0], separators=(",", ":")))')}"
await '"id":15,' 1
printf 'static class Hooks\n{\n    [CompilationHook]\n    static void Check(Compilation compilation, DiagnosticOutput diagnostics) => diagnostics.Report("AP0001"u8, Severity.Warning, default, "seen by the hook"u8);\n}\n' > Hooks.csz
send "{\"jsonrpc\":\"2.0\",\"method\":\"textDocument/didOpen\",\"params\":{\"textDocument\":{\"uri\":\"file://$work/app/Hooks.csz\",\"text\":\"static class Hooks { [CompilationHook] static void Check(Compilation compilation, DiagnosticOutput diagnostics) => diagnostics.Report(\\\"AP0001\\\"u8, Severity.Warning, default, \\\"seen by the hook\\\"u8); }\"}}}"
send "{\"jsonrpc\":\"2.0\",\"method\":\"textDocument/didChange\",\"params\":{\"textDocument\":{\"uri\":\"$uri\"},\"contentChanges\":[{\"text\":\"static class Program { static int Main() => 0; }\"}]}}"
await 'seen by the hook' 1
! grep -q 'dotnet/Other.cs' "$work/out" || { cat "$work/out"; exit 1; }
mkdir "$work/checked"
cp "$work/app/app.csproj" "$work/checked/checked.csproj"
checks='using CDelta; namespace Sample; static class Checks { static int Main() => 0; [Test] static void One() { } [Test] static void Two() { } static class Inner { [Test] static void Deep() { } } }'
printf '%s\n' "$checks" > "$work/checked/Checks.csz"
send "{\"jsonrpc\":\"2.0\",\"method\":\"textDocument/didOpen\",\"params\":{\"textDocument\":{\"uri\":\"file://$work/checked/Checks.csz\",\"text\":\"$checks\"}}}"
send "{\"jsonrpc\":\"2.0\",\"id\":40,\"method\":\"textDocument/codeLens\",\"params\":{\"textDocument\":{\"uri\":\"file://$work/checked/Checks.csz\"}}}"
await '"id":40,' 1
has 40 '"command":"cdelta.run","arguments":\["[^"]*/checked/checked.csproj"\]'
has 40 '"command":"cdelta.test","arguments":\["[^"]*/checked/checked.csproj","Sample.Checks.One"\]'
has 40 '"command":"cdelta.debugTest","arguments":\["[^"]*/checked/checked.csproj","Sample.Checks.Two"\]'
grep -ao '"command":"cdelta.test","arguments":\["[^"]*","[^"]*"' "$work/out" | sed 's/.*","\([^"]*\)"$/\1/' | sort -u > "$work/lens-names"
(cd "$work/checked" && $CDC test checked.csproj --list | cut -f1 | sort) > "$work/listed-names"
test -s "$work/lens-names"
diff "$work/lens-names" "$work/listed-names"
send "{\"jsonrpc\":\"2.0\",\"id\":41,\"method\":\"workspace/executeCommand\",\"params\":{\"command\":\"cdelta.test\",\"arguments\":[\"$work/checked/checked.csproj\",\"Sample.Checks.One\"]}}"
await '"id":41,' 1
has 41 '"result":{"exitCode":0}'
grep -q '"message":"ok Sample.Checks.One"' "$work/out" || { cat "$work/out"; exit 1; }
! grep -q 'Sample.Checks.Two"' <(grep '"message":"ok ' "$work/out") || { echo "the filter ran another test"; exit 1; }
send "{\"jsonrpc\":\"2.0\",\"id\":42,\"method\":\"workspace/executeCommand\",\"params\":{\"command\":\"cdelta.debugTest\",\"arguments\":[\"$work/checked/checked.csproj\",\"Sample.Checks.Two\"]}}"
await '"id":42,' 1
has 42 '"result":{"debug":{"program":"[^"]*/checked/checked.csproj","test":"Sample.Checks.Two"}}'
send '{"jsonrpc":"2.0","id":2,"method":"shutdown"}'
await '"id":2' 1
send '{"jsonrpc":"2.0","method":"exit"}'
wait "$server"
