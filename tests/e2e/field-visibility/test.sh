set -euo pipefail

work="$(mktemp -d)"
trap 'rm -rf "$work" */obj */bin' EXIT

$CDC build app/app.csproj -o "$work/program"
set +e
"$work/program"
status=$?
set -e
test "$status" = 102

sdk="$(cd ../../../sdk/CDelta.Sdk/Sdk && pwd)"
cp -r lib app "$work/"
rm -rf "$work"/*/obj "$work"/*/bin
sed -i "s#\(\.\./\)*sdk/CDelta.Sdk/Sdk#$sdk#" "$work"/*/*.csproj

for access in '_count' '_hidden'; do
    sed -i "s/return Reader.Count(store)/return store.$access + Reader.Count(store)/" "$work/app/Program.csz"
    set +e
    $CDC build "$work/app/app.csproj" > "$work/rejected" 2>&1
    status=$?
    set -e
    test "$status" = 1
    grep -q 'CS0122' "$work/rejected" || { cat "$work/rejected"; exit 1; }
    sed -i "s/store.$access + //" "$work/app/Program.csz"
done
