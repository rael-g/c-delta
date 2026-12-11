set -euo pipefail

work="$(mktemp -d)"
trap 'rm -rf "$work" obj bin' EXIT

$CDC build projection-engine-shapes.csproj -o "$work/program"
"$work/program"
grep -q 'Step(this ref Raw.sh_stream self' obj/cdelta/imports/Sh.cs
grep -q 'Area(in Raw.sh_box box)' obj/cdelta/imports/Sh.cs
grep -q 'delegate void SaySink(string arg0)' obj/cdelta/imports/Sh.cs
grep -q 'ref T Cell<T>(int id) where T : unmanaged' obj/cdelta/imports/Sh.cs
grep -q 'Data<T>(this ref Raw.sh_stream self' obj/cdelta/imports/Sh.cs
