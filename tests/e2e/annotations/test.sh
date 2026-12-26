set -euo pipefail

work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT

$CDC build annotations.csproj -o "$work/annotations"
"$work/annotations"

declarations="$(cat obj/cdelta/imports-cache/*/declarations.ir)"
grep -q 'fn sqlite3_open(.*#\[ann.out(when=slice<u8> const bytes "always")\] #\[ann.owned(release=.* fn sqlite3_close)\] ppDb' <<< "$declarations"
grep -q '^#\[ann.parent(param=slice<u8> const bytes "db")\]$' <<< "$declarations"
grep -q 'ann.borrowed(scope=slice<u8> const bytes "next", param=i64 0)' <<< "$declarations"
grep -q 'ann.context(callback=slice<u8> const bytes "callback", index=i64 0, scope=slice<u8> const bytes "call")' <<< "$declarations"
grep -q 'ann.stop(when=slice<u8> const bytes "nonzero")' <<< "$declarations"

stubs="$(cat obj/cdelta/imports/Sq.g.csz)"
if grep -q 'ann\.' <<< "$stubs"; then echo "it carries an annotation" >&2; exit 1; fi

rm -rf obj bin
