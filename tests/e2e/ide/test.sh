set -euo pipefail

work="$(mktemp -d)"
trap 'exec 7>&- 2>/dev/null || true; rm -rf "$work"' EXIT
export XDG_CACHE_HOME="$work/cache"
sdk="$(cd ../../../sdk/CDelta.Sdk/Sdk && pwd)"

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
printf 'static class Hooks\n{\n    [CompilationHook]\n    static void Check(Compilation compilation, DiagnosticOutput diagnostics) => diagnostics.Report("AP0001"u8, Severity.Warning, default, "seen by the hook"u8);\n}\n' > Hooks.cs
send "{\"jsonrpc\":\"2.0\",\"method\":\"textDocument/didOpen\",\"params\":{\"textDocument\":{\"uri\":\"file://$work/app/Hooks.cs\",\"text\":\"static class Hooks { [CompilationHook] static void Check(Compilation compilation, DiagnosticOutput diagnostics) => diagnostics.Report(\\\"AP0001\\\"u8, Severity.Warning, default, \\\"seen by the hook\\\"u8); }\"}}}"
send "{\"jsonrpc\":\"2.0\",\"method\":\"textDocument/didChange\",\"params\":{\"textDocument\":{\"uri\":\"$uri\"},\"contentChanges\":[{\"text\":\"static class Program { static int Main() => 0; }\"}]}}"
await 'seen by the hook' 1
! grep -q 'dotnet/Other.cs' "$work/out" || { cat "$work/out"; exit 1; }
send '{"jsonrpc":"2.0","id":2,"method":"shutdown"}'
await '"id":2' 1
send '{"jsonrpc":"2.0","method":"exit"}'
wait "$server"
