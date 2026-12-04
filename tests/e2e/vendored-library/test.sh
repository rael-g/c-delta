set -euo pipefail

work="$(mktemp -d)"
trap 'rm -rf "$work" obj bin' EXIT

$CDC build vendored-library.csproj -o "$work/shapes"
set +e
"$work/shapes"
status=$?
set -e
test "$status" = 48

mkdir -p "$work/recipe/recipes"
cp -r Program.cs vendor "$work/recipe/"
sed -e 's|<SourceReference .*/>|<SourceReference Include="shapes" Path="vendor/shapes" Recipe="recipes/shapes.props" />|' \
    -e "s|\.\./\.\./\.\./sdk|$(pwd)/../../../sdk|" vendored-library.csproj > "$work/recipe/recipe.csproj"
cat > "$work/recipe/recipes/shapes.props" <<'XML'
<Project>
  <ItemGroup>
    <CSource Include="src/**/*.c" />
    <CIncludeDir Include="include" />
    <CDefine Include="SHAPES_SCALE" Value="3" Condition="$(CDeltaTarget.Contains('-linux-'))" />
  </ItemGroup>
</Project>
XML
$CDC build "$work/recipe/recipe.csproj" -o "$work/recipe/program"
set +e
"$work/recipe/program"
status=$?
set -e
test "$status" = 48
