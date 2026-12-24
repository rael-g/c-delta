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

rejected() {
    local expected="$1" status=0
    shift
    $CDC build "$@" -o "$work/rejected" > "$work/rejected.log" 2>&1 || status=$?
    test "$status" = 1 || { cat "$work/rejected.log"; exit 1; }
    grep -q 'error CD0001' "$work/rejected.log" || { cat "$work/rejected.log"; exit 1; }
    grep -q "$expected" "$work/rejected.log" || { cat "$work/rejected.log"; exit 1; }
}

rejected 'the file is given more than once' by-default/Program.csz by-default/Program.csz
rejected 'Trace is a BuildOption item more than once' by-option/by-option.csproj
