set -euo pipefail

work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
export XDG_CACHE_HOME="$work/cache"
results="$XDG_CACHE_HOME/cdelta/comptime"

program() {
    mkdir -p "$work/$1"
    cat > "$work/$1/main.csz" <<END
using System;
using CDelta;
using Std;
using static CDelta.Intrinsics;

static unsafe class Program
{
    public struct Table
    {
        public int* Items;
        public int Length;
        public int Letters;
    }

    public static readonly Table Built = Build();

    static Table Build()
    {
        int* local = stackalloc int[4];
        var items = new Span<int>(local, 4);
        for (int i = 0; i < items.Length; i++)
        {
            items[i] = i * $2;
        }

        Span<int> kept = Mem.Dupe<int>(Builtin.ComptimeAllocator, items);
        fixed (int* start = kept)
        {
            return new Table { Items = start, Length = kept.Length, Letters = Embed("letters.txt").Length };
        }
    }

    static int Main() => Built.Items[Built.Length - 1] + Built.Letters;
}
END
    printf '%s' "$3" > "$work/$1/letters.txt"
}

expect() {
    $CDC build "$work/$1/main.csz" -o "$work/$1/main" > "$work/log" 2>&1 || { cat "$work/log"; exit 1; }
    set +e
    "$work/$1/main"
    status=$?
    set -e
    test "$status" = "$2" || { echo "$1: exit $status, expected $2"; exit 1; }
}

entries() {
    find "$results" -type f ! -name ".*" ! -name "*.lock" | wc -l
}

stored() {
    test "$(entries)" = "$1" || { echo "$(entries) entries, expected $1"; exit 1; }
}

program first 10 abc
expect first 33
stored 1
entry="$(find "$results" -type f ! -name ".*" ! -name "*.lock")"
inode="$(stat -c %i "$entry")"
touch -d '10 days ago' "$entry"
expect first 33
test "$(stat -c %i "$entry")" = "$inode"
test -n "$(find "$entry" -mmin -5)"

touch -d '40 days ago' "$results/abandoned"
expect first 33
test -e "$results/abandoned"
touch -d '2 days ago' "$results/.evicted"
expect first 33
test ! -e "$results/abandoned"
test -e "$entry"

program second 10 abc
expect second 33
stored 1

program first 20 abc
expect first 63
stored 2

program first 20 abcde
expect first 65
stored 3

for entry in $(find "$results" -type f ! -name "*.lock"); do
    printf 'x' >> "$entry"
done
expect first 65
stored 3
expect first 65

mkdir -p "$work/heap"
cp ../../conformance/comptime/heap.csz "$work/heap/main.csz"
emit() {
    rm -rf "$XDG_CACHE_HOME/cdelta/files"
    $CDC build "$work/heap/main.csz" --emit-c -o "$work/heap/main" > "$work/log" 2>&1 ||
        { cat "$work/log"; exit 1; }
    cp "$XDG_CACHE_HOME"/cdelta/files/*/main.c "$work/$1.c"
}

before="$(entries)"
emit cold
test "$(entries)" -gt "$before"
emit warm
cmp "$work/cold.c" "$work/warm.c" || { diff "$work/cold.c" "$work/warm.c" | head -20; exit 1; }
