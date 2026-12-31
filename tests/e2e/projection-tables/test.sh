set -euo pipefail

work="$(mktemp -d)"
trap 'rm -rf "$work" obj bin' EXIT

$CDC build projection-tables.csproj -o "$work/program"
"$work/program"
diff -u Tables.expected obj/cdelta/imports/Tables.csz
grep -q 'public interface ICounter' obj/cdelta/imports/Tables.csz
grep -q 'CTableForm.Context' obj/cdelta/imports/Tables.csz
grep -q 'CTableForm.Object' obj/cdelta/imports/Tables.csz
