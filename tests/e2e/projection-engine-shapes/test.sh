set -euo pipefail

work="$(mktemp -d)"
trap 'rm -rf "$work" obj bin' EXIT

$CDC build projection-engine-shapes.csproj -o "$work/program"
"$work/program"
grep -q 'Step(this ref Stream self' obj/cdelta/imports/Sh.csz
grep -q 'Area(in Box box)' obj/cdelta/imports/Sh.csz
grep -q 'delegate void SaySink(string arg0)' obj/cdelta/imports/Sh.csz
grep -q 'ref T Cell<T>(int id) where T : unmanaged' obj/cdelta/imports/Sh.csz
grep -q 'Data<T>(this ref Stream self' obj/cdelta/imports/Sh.csz
grep -q 'ReadOnlySpan<int> Items()' obj/cdelta/imports/Sh.csz
grep -q 'List WithOn(bool value)' obj/cdelta/imports/Sh.csz
grep -q 'StepSlot' obj/cdelta/imports/Sh.csz
grep -q 'Desc WithUser(IDesc value)' obj/cdelta/imports/Sh.csz
