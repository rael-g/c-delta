set -euo pipefail

work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT

$CDC build Program.csz -o "$work/program" 2> /dev/null
for file in Program.gdb.py Program.lldb.py Program.natvis; do
    test -s "$work/$file" || { echo "missing $file"; exit 1; }
done
mkdir "$work/fast"
$CDC build Program.csz --mode ReleaseFast -o "$work/fast/program" 2> /dev/null
test ! -e "$work/fast/Program.gdb.py"

line="$(grep -n 'Console.WriteLine(name)' Program.csz | cut -d: -f1)"

expect() {
    grep -qF -- "$2" "$1" || { echo "missing: $2"; cat "$1"; exit 1; }
}

if command -v gdb > /dev/null; then
    gdb -batch -nx \
        -ex "source $work/Program.gdb.py" \
        -ex "break Program.csz:$line" \
        -ex run \
        -ex "print name" -ex "print numbers" -ex "print color" -ex "print present" -ex "print absent" \
        -ex "print shape" -ex "print failed" -ex "print succeeded" \
        "$work/program" > "$work/gdb.out" 2>&1
    expect "$work/gdb.out" '$1 = "hello"'
    expect "$work/gdb.out" '$2 = len 3 = {0, 5, 0}'
    expect "$work/gdb.out" '$3 = Green'
    expect "$work/gdb.out" '$4 = 7'
    expect "$work/gdb.out" '$5 = None'
    expect "$work/gdb.out" '$6 = Rect({Width = 2, Height = 4})'
    expect "$work/gdb.out" '$7 = Err(Missing)'
    expect "$work/gdb.out" '$8 = Ok(3)'
else
    echo "gdb not installed, skipping its formatter check"
fi

lldb="$(command -v lldb lldb-18 lldb-19 lldb-20 2> /dev/null | head -1 || true)"
if [[ -n "$lldb" ]]; then
    load="script import importlib.util, sys; spec = importlib.util.spec_from_file_location('cdelta_formatters', '$work/Program.lldb.py'); module = importlib.util.module_from_spec(spec); sys.modules[spec.name] = module; spec.loader.exec_module(module); module.__lldb_init_module(lldb.debugger, globals())"
    "$lldb" -b -o "$load" \
        -o "breakpoint set -f Program.csz -l $line" \
        -o run \
        -o "frame variable name numbers color present absent shape failed succeeded" \
        "$work/program" > "$work/lldb.out" 2>&1
    expect "$work/lldb.out" 'name = "hello"'
    expect "$work/lldb.out" 'numbers = len = 3 {'
    expect "$work/lldb.out" '[1] = 5'
    expect "$work/lldb.out" 'color = 1 Green'
    expect "$work/lldb.out" 'present = 7'
    expect "$work/lldb.out" 'absent = None'
    expect "$work/lldb.out" 'shape = Rect('
    expect "$work/lldb.out" 'failed = Err(Missing)'
    expect "$work/lldb.out" 'succeeded = Ok(3)'
else
    echo "lldb not installed, skipping its formatter check"
fi
