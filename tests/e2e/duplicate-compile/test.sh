set -euo pipefail

work="$(mktemp -d)"
trap 'rm -rf "$work" */obj */bin' EXIT

for project in by-default by-items; do
    set +e
    $CDC build "$project/$project.csproj" -o "$work/$project" > "$work/$project.log" 2>&1
    status=$?
    set -e
    test "$status" = 1 || { cat "$work/$project.log"; exit 1; }
    grep -q 'error CD0001' "$work/$project.log" || { cat "$work/$project.log"; exit 1; }
    grep -q 'Program.csz is a Compile item more than once' "$work/$project.log" || { cat "$work/$project.log"; exit 1; }
done
