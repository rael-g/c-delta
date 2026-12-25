set -euo pipefail

source ../projection-csharp.sh

copy_project probe-projection-csharp-slot-callbacks
rm -- "${project:?}/Suite.csproj" "${project:?}/Program.cs"
project_csharp

mkdir "$work/lib"
clang -shared -fPIC -I"$project/native" -o "$work/lib/libslots.so" "$project/native/slots.c"

run_suite
