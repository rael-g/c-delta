source ../projection-zig.sh

copy_project projection-probe
project_zig

shims=("$generated/Probe.shim.c" "$generated/Extra.shim.c")
run_suite "$project/native/probe.c" "${shims[@]}" -I "$project/native" -lc

arguments=(project "$project/projection-probe.csproj" --lang zig --out "$generated")
rm "$generated/tests.zig"
echo stale > "$generated/old.zig"
echo kept > "$generated/mine.zig"
echo old.zig >> "$generated/.cdelta-project"
echo changed >> "$generated/probe.zig"
if $CDC "${arguments[@]}" --check 2> "$work/check.log"; then
    exit 1
fi
grep -q "probe.zig differs" "$work/check.log"
grep -q "old.zig is in .cdelta-project" "$work/check.log"
$CDC "${arguments[@]}"
test ! -e "$generated/old.zig"
test -e "$generated/mine.zig"
$CDC "${arguments[@]}" --check

cp "$project/Probe.csharp.projection" "$work/options"
echo "library probe" > "$project/Probe.zig.projection"
added='<CProjection Include="Probe.zig.projection" />'
sed -i "s|<CProjection Include=\"Probe.projection\" />|&$added|" "$project/projection-probe.csproj"
if $CDC "${arguments[@]}" > "$work/library.log" 2>&1; then
    exit 1
fi
grep -q CD6018 "$work/library.log"
echo "case fields keep" > "$project/Probe.zig.projection"
if $CDC "${arguments[@]}" > "$work/case.log" 2>&1; then
    exit 1
fi
grep -q CD6018 "$work/case.log"
echo "name pr_dup_second Second" > "$project/Probe.zig.projection"
$CDC "${arguments[@]}"
grep -q "pub fn Second()" "$generated/probe.zig"

cat >> "$project/native/extra.h" <<'HEADER'
#ifdef _WIN32
typedef int ex_system;
#else
typedef float ex_system;
#endif
ex_system ex_system_value(void);
HEADER
$CDC "${arguments[@]}"
grep -qx "skip ex_system_value: layout" "$generated/Extra.zig.refusals"

echo 'void ex_poll(void* user, void (*ready)(void* user));' >> "$project/native/extra.h"
echo 'ex_poll.user ann.context(callback: ready, index: 0, scope: call)' >> "$project/probe.ann"
$CDC "${arguments[@]}"
grep -q 'pub fn poll(context: anytype, comptime ready: fn (@TypeOf(context)) void) void' "$generated/extra.zig"

sed -i 's|, Project = "Probe"||' "$project/Program.csz"
sed -i '/Include="Probe\./d' "$project/projection-probe.csproj"
$CDC "${arguments[@]}"
grep -qx "skip ex_norm: foreign" "$generated/Extra.zig.refusals"
test ! -e "$generated/probe.zig"
