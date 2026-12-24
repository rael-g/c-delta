set -euo pipefail

work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT

cp -r project "$work/with space"
sdk="$(cd ../../../sdk/CDelta.Sdk/Sdk && pwd)"
sed -i "s#\.\./\.\./\.\./\.\./sdk/CDelta.Sdk/Sdk#$sdk#" "$work/with space/app.csproj"
cd "$work/with space"
mkdir lib
printf 'int extra(void) { return 0; }\n' > "$work/extra.c"
cc -c "$work/extra.c" -o "$work/extra.o"
ar rcs lib/libextra.a "$work/extra.o"

$CDC build app.csproj -o "$work/program" --dep-file "$work/program.d"
for file in app.csproj Program.csz "extra data#1.txt" 'cost$.h' value.h unit.c unit.h unit_value.h lib/libextra.a; do
    escaped="$(sed -e 's/ /\\ /g' -e 's/#/\\#/g' -e 's/\$/$$/g' <<< "$PWD/$file")"
    grep -qF "$escaped" "$work/program.d" || { echo "missing $file"; cat "$work/program.d"; exit 1; }
done
if grep -q '/obj/cdelta/' "$work/program.d"; then
    cat "$work/program.d"
    exit 1
fi

cp "$work/program.d" "$work/first.d"
$CDC build app.csproj -o "$work/program" --dep-file "$work/program.d"
diff "$work/first.d" "$work/program.d"

$CDC build app.csproj --toolchain zig -o "$work/zig-program" --dep-file "$work/zig.d"
"$work/zig-program"
grep -qF 'lib/libextra.a' "$work/zig.d"

cat > "$work/Makefile" <<MAKE
$work/program:
	$CDC build "$work/with space/app.csproj" -o "$work/program" --dep-file "$work/program.d"
-include $work/program.d
MAKE

up_to_date() {
    make -C "$work" -q "$work/program"
}

up_to_date
for file in "extra data#1.txt" 'cost$.h' value.h unit_value.h Program.csz; do
    touch -d '1 hour' "$file"
    if up_to_date; then
        echo "a change of $file is not seen"
        exit 1
    fi
    touch -d '1 hour ago' "$file"
    up_to_date
done
