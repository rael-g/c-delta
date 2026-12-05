set -euo pipefail

work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT

$CDC build Program.cs -o "$work/hello"
test "$("$work/hello")" = "hello"

$CDC run Program.cs --mode ReleaseFast -o "$work/hello-fast" | grep -qx hello

stages="load toolchain imports bind hooks core generate compile link total"
$CDC build Program.cs -o "$work/timed" --time 2> "$work/times"
test "$(sed -nE 's/^time: ([a-z]+) [0-9]+ ms$/\1/p' "$work/times" | xargs)" = "$stages"
test "$(wc -l < "$work/times")" = 10

$CDC run Program.cs -o "$work/ran" --time 2> "$work/times" | grep -qx hello
test "$(wc -l < "$work/times")" = 10
