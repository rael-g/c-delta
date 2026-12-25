source ../projection-zig.sh

copy_project projection-probe
project_zig

grep -qx "no implementation pr_gallery.sum: sequence of tables" "$generated/Probe.zig.refusals"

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
cat > "$project/Probe.zig.projection" <<'NAMES'
name pr_vec vec_point
name pr_vec.x HorizontalPart
name pr_dup_second SecondTry
name pr_box_value ReadValue
name pr_shape.area SurfaceArea
name pr_default.factor ScaleBy
name PR_LIMIT MaxItems
name PR_COLOR_GREEN LeafGreen
name PR_BAD NotGood
NAMES
$CDC "${arguments[@]}"
expected=(
    "pub const VecPoint = extern struct"
    "horizontal_part: f32,"
    "pub fn secondTry()"
    "pub fn readValue("
    "pub fn surfaceArea("
    "scale_by: i32"
    "pub const max_items:"
    "leaf_green = 1,"
    "not_good = 2,"
    "NotGood,"
    "error.NotGood => 2,"
)
for text in "${expected[@]}"; do
    grep -qF -- "$text" "$generated/probe.zig" || { echo "missing: $text" >&2; exit 1; }
done
zig ast-check "$generated/probe.zig"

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
