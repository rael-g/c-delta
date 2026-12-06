set -euo pipefail

work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT

$CDC build annotations.csproj -o "$work/annotations"
"$work/annotations"

declarations="$(cat obj/cdelta/imports-cache/*/declarations.ir)"
grep -q 'fn sqlite3_open(.*#\[ann.out(when=slice<u8> const bytes "always")\] #\[ann.owned(release=.* fn sqlite3_close)\] ppDb' <<< "$declarations"
grep -q '^#\[ann.parent(param=slice<u8> const bytes "db")\]$' <<< "$declarations"
grep -q 'ann.stop(when=slice<u8> const bytes "nonzero")' <<< "$declarations"

stubs="$(cat obj/cdelta/imports/Sq.g.cs)"
! grep -q 'ann\.' <<< "$stubs"

rm -rf obj bin
