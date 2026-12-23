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
grep -q "where T : unmanaged" "$generated/Probe.cs"
! grep -q "where T : struct" "$generated/Probe.cs"

arguments=(project "$project/projection-probe.csproj" --lang csharp --out "$generated")
echo stale > "$generated/Old.cs"
echo kept > "$generated/Mine.cs"
echo Old.cs >> "$generated/.cdelta-project"
echo changed >> "$generated/Probe.cs"
if $CDC "${arguments[@]}" --check 2> "$work/check.log"; then
    exit 1
fi
grep -q "Probe.cs differs" "$work/check.log"
grep -q "Old.cs is in .cdelta-project" "$work/check.log"
$CDC "${arguments[@]}"
test ! -e "$generated/Old.cs"
test -e "$generated/Mine.cs"
$CDC "${arguments[@]}" --check

cp "$project/Probe.csharp.projection" "$work/library"
echo "" > "$project/Probe.csharp.projection"
if $CDC "${arguments[@]}" > "$work/library.log" 2>&1; then
    exit 1
fi
grep -q CD6018 "$work/library.log"
cp "$work/library" "$project/Probe.csharp.projection"

cat >> "$project/native/extra.h" <<'HEADER'
#ifdef _WIN32
typedef int ex_system;
#else
typedef float ex_system;
#endif
ex_system ex_system_value(void);
HEADER
$CDC "${arguments[@]}"
grep -qx "skip ex_system_value: layout" "$generated/Extra.csharp.refusals"

sed -i 's|, Project = "Probe"||' "$project/Program.csz"
sed -i '/Include="Probe\./d' "$project/projection-probe.csproj"
$CDC "${arguments[@]}"
grep -qx "skip ex_norm: foreign" "$generated/Extra.csharp.refusals"
test ! -e "$generated/Probe.cs"
