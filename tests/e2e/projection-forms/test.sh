set -euo pipefail

source ../projection-csharp.sh

copy_project projection-forms
rm -- "${project:?}/Suite.csproj" "${project:?}/Program.cs" "${project:?}/tests.zig" "${project:?}/lost.zig"

$CDC build "$project/forms.csproj" -o "$work/program"
"$work/program" || { echo "exit $?"; exit 1; }
if FM_LOSE=1 "$work/program" > "$work/lost" 2>&1; then
    echo "a null C gave did not panic"
    exit 1
fi
grep -q "fm_vec_lost gave null" "$work/lost"

project_csharp
for refused in fm_rename fm_rename_maybe fm_renamer.rename fm_relabel; do
    grep -qx "skip $refused: ann.text" "$generated/Forms.csharp.refusals"
done
mkdir "$work/lib"
clang -shared -fPIC -I"$project/native" -o "$work/lib/libforms.so" "$project/native/forms.c"
run_suite

zig_project=(project "$project/forms.csproj" --lang zig --out "$work/zig")
$CDC "${zig_project[@]}"
$CDC "${zig_project[@]}" --check
grep -qF 'fn (@TypeOf(context), bytes: []const u8) void' "$work/zig/forms.zig"
for refused in fm_tabs_each fm_feeder.tabs; do
    grep -qx "skip $refused: ann.sequence" "$work/zig/"*.zig.refusals
done
cp "$suite/tests.zig" "$work/zig/tests.zig"
zig test "$work/zig/tests.zig" --cache-dir "$work/zig-cache" "$project/native/forms.c" -I "$project/native" -lc
cp "$suite/lost.zig" "$work/zig/lost.zig"
if zig test "$work/zig/lost.zig" --cache-dir "$work/zig-cache" "$project/native/forms.c" -I "$project/native" -lc > "$work/lost.zig.log" 2>&1; then
    echo "a null C gave did not panic in Zig"
    exit 1
fi
grep -q "attempt to use null value" "$work/lost.zig.log"
