set -euo pipefail

work="$(mktemp -d)"
trap 'exec 7>&- 2>/dev/null || true; rm -rf "$work"' EXIT
export XDG_CACHE_HOME="$work/cache"
mkdir "$work/plain"
printf '#!/bin/sh\nexit 3\n' > "$work/crashing"
chmod +x "$work/crashing"

send() {
    local LC_ALL=C
    printf 'Content-Length: %d\r\n\r\n%s' "${#1}" "$1" >&7
}

await() {
    for _ in $(seq 600); do
        test "$(grep -o "$1" "$2" | wc -l)" -ge "$3" && return
        read -rt 0.1 <> <(:) || true
    done
    cat "$2"
    exit 1
}

for editor in "$work/missing" "$work/crashing"; do
    rm -f "$work/out" "$work/log"
    mkfifo "$work/in"
    CDELTA_EDITOR="$editor" $CDC lsp < "$work/in" > "$work/out" 2> "$work/log" &
    server=$!
    exec 7> "$work/in"
    uri="file://$work/plain/Loose.csz"
    send '{"jsonrpc":"2.0","id":1,"method":"initialize","params":{}}'
    await '"completionProvider"' "$work/out" 1
    send "{\"jsonrpc\":\"2.0\",\"method\":\"textDocument/didOpen\",\"params\":{\"textDocument\":{\"uri\":\"$uri\",\"text\":\"using Std; static class Loose { static void Main() { Console. } }\"}}}"
    await '"diagnostics"' "$work/out" 1
    send "{\"jsonrpc\":\"2.0\",\"id\":2,\"method\":\"textDocument/completion\",\"params\":{\"textDocument\":{\"uri\":\"$uri\"},\"position\":{\"line\":0,\"character\":58}}}"
    await '"id":2,"result":null' "$work/out" 1
    send "{\"jsonrpc\":\"2.0\",\"method\":\"textDocument/didChange\",\"params\":{\"textDocument\":{\"uri\":\"$uri\"},\"contentChanges\":[{\"text\":\"using Std; static class Loose { static void Main() { missing; } }\"}]}}"
    await '"code":"CS0103"' "$work/out" 1
    send '{"jsonrpc":"2.0","id":3,"method":"shutdown"}'
    await '"id":3' "$work/out" 1
    send '{"jsonrpc":"2.0","method":"exit"}'
    wait "$server"
    exec 7>&-
    rm "$work/in"
    grep -q 'cdelta-editor' "$work/log" || { cat "$work/log"; exit 1; }
done
