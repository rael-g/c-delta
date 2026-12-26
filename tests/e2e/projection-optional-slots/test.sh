set -euo pipefail

source ../projection-csharp.sh

copy_project projection-optional-slots
rm -- "${project:?}/Suite.csproj" "${project:?}/Program.cs" "${project:?}/tests.zig"

$CDC build "$project/jobs.csproj" -o "$work/program"
status=0
"$work/program" || status=$?
test "$status" = 42

project_csharp
grep -qx "skip job_table.names: ann.text" "$generated/Jobs.csharp.refusals"
mkdir "$work/lib"
clang -shared -fPIC -I"$project/native" -o "$work/lib/libjobs.so" "$project/native/jobs.c"
run_suite

zig_project=(project "$project/jobs.csproj" --lang zig --out "$work/zig")
$CDC "${zig_project[@]}"
$CDC "${zig_project[@]}" --check
cp "$suite/tests.zig" "$work/zig/tests.zig"
zig test "$work/zig/tests.zig" --cache-dir "$work/zig-cache" "$project/native/jobs.c" -I "$project/native" -lc
