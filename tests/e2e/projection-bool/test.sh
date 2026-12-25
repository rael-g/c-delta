set -euo pipefail

source ../projection-csharp.sh

copy_project projection-bool
rm -- "${project:?}/Suite.csproj" "${project:?}/Program.cs" "${project:?}/tests.zig"

$CDC build "$project/flags.csproj" -o "$work/program"
"$work/program" || { echo "exit $?"; exit 1; }

project_csharp
mkdir "$work/lib"
shared="clang -shared -fPIC -I$project/native"
$shared -o "$work/lib/libflags.so" "$project/native/flags.c"
$shared -o "$work/lib/libFlags.shim.so" "$generated/Flags.shim.c"
run_suite

zig_project=(project "$project/flags.csproj" --lang zig --out "$work/zig")
$CDC "${zig_project[@]}"
$CDC "${zig_project[@]}" --check
cp "$suite/tests.zig" "$work/zig/tests.zig"
zig test "$work/zig/tests.zig" "$work/zig/Flags.shim.c" "$project/native/flags.c" --cache-dir "$work/zig-cache" -I "$project/native" -lc
