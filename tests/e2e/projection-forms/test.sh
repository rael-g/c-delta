set -euo pipefail

source ../projection-csharp.sh

copy_project projection-forms
rm -- "${project:?}/Suite.csproj" "${project:?}/Program.cs" "${project:?}/tests.zig"

$CDC build "$project/forms.csproj" -o "$work/program"
"$work/program" || { echo "exit $?"; exit 1; }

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
cp "$suite/tests.zig" "$work/zig/tests.zig"
zig test "$work/zig/tests.zig" --cache-dir "$work/zig-cache" "$project/native/forms.c" -I "$project/native" -lc
