set -euo pipefail

work="$(mktemp -d)"
trap 'rm -rf "$work" obj bin' EXIT

$CDC build projection-type.csproj -o "$work/program"
"$work/program"
grep -q 'Mine.Vec2 Add(Mine.Vec2' obj/cdelta/imports/Ke.csz

variant() {
    mkdir "$work/$1"
    sed -e "s|\.\./\.\./\.\./sdk|$(pwd)/../../../sdk|" projection-type.csproj > "$work/$1/$1.csproj"
    cp vec.h Program.csz Ke.projection "$work/$1/"
    sed -i "$2" "$work/$1/Program.csz"
}

refused() {
    set +e
    $CDC build "$work/$1/$1.csproj" -o "$work/$1/program" > "$work/$1/out" 2>&1
    status=$?
    set -e
    test "$status" = 1
    grep -q 'Ke.projection([0-9]*,1): error CD6018' "$work/$1/out"
    grep -q "Ke.projection([0-9]*,1): note: .*$2" "$work/$1/out"
}

variant size 's|public float Y;|public float Y; public float Z;|'
refused size 'differ in size'

variant unreached 's|public float Y;|public float Y; public float Z;|;s|Mine.Vec2 sum = Ke.Api.Add(a, b);|Mine.Vec2 sum = a;|'
refused unreached 'differ in size'

variant union 's|public float Value;|public int Value;|;s|word.Value = 1.5f|word.Value = 1|;s|copy.Value == 1.5f|copy.Value == 1|'
refused union 'differ in type'

variant kind 's|public float Y;|public int Y;|'
refused kind 'differ in type'

variant fields 's|public float X;|public float X; public float Pad;|;s|public float Y;|public double Y;|'
refused fields 'differ in the number of fields\|differ in size'

variant missing 's|struct Vec2|struct Other|;s|Mine.Vec2 |Mine.Other |g;s|new Mine.Vec2|new Mine.Other|g'
set +e
$CDC build "$work/missing/missing.csproj" -o "$work/missing/program" > "$work/missing/out" 2>&1
status=$?
set -e
test "$status" = 1
grep -q 'error CS' "$work/missing/out"
