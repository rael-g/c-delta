source ../projection-csharp.sh

copy_project projection-probe
project_csharp

mkdir "$work/lib"
shared="clang -shared -fPIC -I$project/native"
$shared -o "$work/lib/libprobe.so" "$project/native/probe.c"
for namespace in Probe Extra; do
    $shared -o "$work/lib/lib$namespace.shim.so" "$generated/$namespace.shim.c"
done

run_suite
