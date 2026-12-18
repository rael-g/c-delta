set -euo pipefail

work="$(mktemp -d)"
trap 'rm -rf "$work" tests/obj tests/bin' EXIT

program_line="$(grep -n 'Console.WriteLine(name)' Program.csz | cut -d: -f1)"
first_line="$(grep -n 'Console.WriteLine(marker)' tests/Pair.csz | head -1 | cut -d: -f1)"
second_line="$(grep -n 'Console.WriteLine(marker)' tests/Pair.csz | tail -1 | cut -d: -f1)"

scenario() {
    python3 -I - "$CDC" "$PWD" "$@" <<'PY'
import json
import sys

cdc, here, kind, debugger, program_line, first_line, second_line = sys.argv[1:]
launch = {"debugger": debugger}
if kind == "program":
    launch["program"] = here + "/Program.csz"
    breakpoints = {here + "/Program.csz": [int(program_line)]}
    stop_in = "cd_Program_Main"
    expected = {
        "name": "hello",
        "numbers": "len 3" if debugger == "gdb" else "len = 3",
        "color": "Green",
        "present": "7",
        "absent": "None",
        "shape": "Rect",
        "failed": "Err(Missing)",
        "succeeded": "Ok(3)",
    }
else:
    launch["program"] = here + "/tests/tests.csproj"
    launch["test"] = "Sample.Pair.Second"
    breakpoints = {here + "/tests/Pair.csz": [int(first_line), int(second_line)]}
    stop_in = "Second"
    expected = {"marker": "second"}
print(json.dumps({"argv": cdc.split() + ["dap"], "launch": launch, "breakpoints": breakpoints, "stopIn": stop_in, "expected": expected}))
PY
}

for debugger in lldb gdb; do
    case "$debugger" in
        lldb) command -v lldb-dap lldb-dap-18 lldb-dap-19 lldb-dap-20 > /dev/null 2>&1 || { echo "lldb-dap not installed, skipping the lldb sessions"; continue; } ;;
        gdb) command -v gdb > /dev/null || { echo "gdb not installed, skipping the gdb sessions"; continue; } ;;
    esac
    for kind in program test; do
        echo "== $debugger $kind"
        python3 -I client.py "$(scenario "$kind" "$debugger" "$program_line" "$first_line" "$second_line")"
    done
done
