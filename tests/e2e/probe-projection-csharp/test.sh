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
if grep -q "where T : struct" "$generated/Probe.cs"; then echo "Probe.cs constrains a type parameter to struct" >&2; exit 1; fi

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

cat >> "$project/native/extra.h" <<'HEADER'
enum ex_verdict { EX_YES, EX_NO, EX_NEVER };
#define EX_DONE_OK 0
enum ex_count { EX_COUNT_FIRST };
enum ex_poke { EX_POKE_FIRST };
int ex_ask(enum ex_verdict (*judge)(void* user), void* user);
typedef struct ex_ops {
    enum ex_count (*count)(void* context);
    enum ex_poke (*poke)(void* context);
} ex_ops;
void ex_ops_use(const ex_ops* table, void* context);
HEADER
cat >> "$project/probe.ann" <<'ANNOTATIONS'
ex_verdict ann.status(type: ex_verdict, success: EX_YES)
ex_ask.user ann.context(callback: judge, index: 0, scope: call)
ex_ops ann.table(context: context)
ex_ops_use.context ann.context(callback: table, index: 0, scope: call)
ex_count ann.status(type: "EX_DONE_", success: nonnegative)
ex_poke ann.status(type: "EX_DONE_", success: zero)
ANNOTATIONS
$CDC "${arguments[@]}"
grep -q "return (RawExtra.ex_verdict)(1L);" "$generated/Extra.cs"
grep -q "return unchecked((RawExtra.ex_count)(-1L));" "$generated/Extra.cs"
grep -q "return (RawExtra.ex_poke)(1L);" "$generated/Extra.cs"

sed -i 's|, Project = "Probe"||' "$project/Program.csz"
sed -i '/Include="Probe\./d' "$project/projection-probe.csproj"
$CDC "${arguments[@]}"
grep -qx "skip ex_norm: foreign" "$generated/Extra.csharp.refusals"
test ! -e "$generated/Probe.cs"
