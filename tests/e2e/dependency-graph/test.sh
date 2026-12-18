set -euo pipefail

work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
work="$(cd "$work" && pwd -P)"

mkdir -p "$work/app" "$work/lib" "$work/vendor"
echo 'int shapes(void) { return 1; }' > "$work/vendor/shapes.c"
cat > "$work/lib/lib.csproj" <<'XML'
<Project>
  <ItemGroup>
    <NativeLibrary Include="m" Linkage="Static" />
  </ItemGroup>
</Project>
XML
cat > "$work/app/app.csproj" <<'XML'
<Project>
  <ItemGroup>
    <ProjectReference Include="../lib/lib.csproj" />
    <SourceReference Include="shapes" Path="../vendor" Sources="*.c" Linkage="Dynamic" />
  </ItemGroup>
</Project>
XML

cd "$work/app"
$CDC deps > "$work/graph"
digest="$(cut -f2 <<< "$(grep '^shapes' "$work/graph")")"
test "${#digest}" = 12
printf 'CDelta.Std\t-\tstd\tStatic\t%s(0)\nlib\t-\tproject\tStatic\t%s(3)\nm\t-\tnative\tStatic\t%s(3)\nshapes\t%s\tsource\tDynamic\t%s(4)\n' \
    "$work/app/app.csproj" "$work/app/app.csproj" "$work/lib/lib.csproj" "$digest" "$work/app/app.csproj" > "$work/expected"
diff "$work/expected" "$work/graph"

$CDC deps --json > "$work/graph.json"
grep -q '"via": \[' "$work/graph.json"

cp "$work/app/app.csproj" "$work/app/other.csproj"
if $CDC deps 2> "$work/errors"; then
    exit 1
fi
grep -q 'error CD0001' "$work/errors"
