set -euo pipefail

work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
export XDG_CACHE_HOME="$work/cache"
sdk="$(cd ../../../sdk/CDelta.Sdk/Sdk && pwd)"

mkdir "$work/app"
cp -r app.csproj Program.csz data "$work/app/"
sed -i "s#\(\.\./\)*sdk/CDelta.Sdk/Sdk#$sdk#" "$work/app/app.csproj"
cd "$work/app"
table="$(pwd -P)/data/table.txt"

$CDC build app.csproj > "$work/warned" 2>&1 || { cat "$work/warned"; exit 1; }
grep -qxF "$table(1,3): warning IL0002: a doubtful mark" "$work/warned" || { cat "$work/warned"; exit 1; }

printf '  !\n' >> data/table.txt
! $CDC build app.csproj > "$work/rejected" 2>&1 || { cat "$work/rejected"; exit 1; }
grep -qxF "$table(2,3): error IL0001: a rejected mark" "$work/rejected" || { cat "$work/rejected"; exit 1; }

for mark in 0 '>'; do
    printf '%s\n' "$mark" > data/table.txt
    ! $CDC build app.csproj > "$work/outside" 2>&1 || { cat "$work/outside"; exit 1; }
    grep -q 'error CD4007: illegal behavior during comptime$' "$work/outside" || { cat "$work/outside"; exit 1; }
    grep -q 'note: index out of bounds$' "$work/outside" || { cat "$work/outside"; exit 1; }
done
