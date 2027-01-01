set -euo pipefail

work="$(mktemp -d)"
trap 'rm -rf "$work" obj bin' EXIT

stage() {
    mkdir "$work/$1"
    cp app.csproj "$work/$1/app.csproj"
    cp "$2" "$work/$1/Program.csz"
    sed -i "s#\.\./\.\./\.\./#$PWD/../../../#; s#<OutputType>Exe</OutputType>#<OutputType>Exe</OutputType><AllocationPanics>Deny</AllocationPanics>#" "$work/$1/app.csproj"
}

stage denied Program.csz
set +e
$CDC build "$work/denied/app.csproj" -o "$work/denied/program" > "$work/denied/out" 2>&1
status=$?
set -e
test "$status" = 1
for line in 10 11 12 13 14 15 16 17 18 19 20 21; do
    grep -q "Program.csz($line,.*CD2011" "$work/denied/out" || { cat "$work/denied/out"; exit 1; }
done
test "$(grep -c 'error CD2011' "$work/denied/out")" = 12 || { cat "$work/denied/out"; exit 1; }

stage reserved reserved.csz
$CDC build "$work/reserved/app.csproj" -o "$work/reserved/program"

stage setters setters.csz
set +e
$CDC build "$work/setters/app.csproj" -o "$work/setters/program" > "$work/setters/out" 2>&1
status=$?
set -e
test "$status" = 1
for line in 8 9 10 11; do
    grep -q "Program.csz($line,.*CD2011" "$work/setters/out" || { cat "$work/setters/out"; exit 1; }
done

stage events events.csz
set +e
$CDC build "$work/events/app.csproj" -o "$work/events/program" > "$work/events/out" 2>&1
status=$?
set -e
test "$status" = 1
for line in 18 19; do
    grep -q "Program.csz($line,.*CD2011" "$work/events/out" || { cat "$work/events/out"; exit 1; }
done
test "$(grep -c 'error CD2011' "$work/events/out")" = 2 || { cat "$work/events/out"; exit 1; }
