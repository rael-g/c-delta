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
cp -r Program.csz vendor "$work/recipe/"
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

cat > "$work/recipe/vendor/shapes/config.h.in" <<'H'
#cmakedefine SHAPES_ENABLED
#cmakedefine01 SHAPES_MISSING
#cmakedefine SHAPES_ABSENT
#define SHAPES_SCALE @SCALE@
H
cat > "$work/recipe/vendor/shapes/auto.h.in" <<'H'
#undef SHAPES_AUTO
#undef SHAPES_OFF
H
cat > "$work/recipe/vendor/shapes/src/configured.c" <<'C'
#include "config.h"
#include "nested/auto.h"
#if !defined(SHAPES_ENABLED) || SHAPES_MISSING || defined(SHAPES_ABSENT) || SHAPES_AUTO != 5 || defined(SHAPES_OFF)
#error the generated headers are wrong
#endif
C
cat > "$work/recipe/recipes/shapes.props" <<'XML'
<Project>
  <ItemGroup>
    <CSource Include="src/**/*.c" />
    <CIncludeDir Include="include" />
    <CConfigHeader Include="config.h.in" Style="CMake" Header="config.h" Values="SHAPES_ENABLED=1;SHAPES_MISSING=;SHAPES_ABSENT=;SCALE=3" />
    <CConfigHeader Include="auto.h.in" Style="Autoconf" Header="nested/auto.h" Values="SHAPES_AUTO=5;SHAPES_OFF=" />
  </ItemGroup>
</Project>
XML
sed -i '1i #include "config.h"' "$work/recipe/vendor/shapes/src/inner/math.c"
$CDC build "$work/recipe/recipe.csproj" -o "$work/recipe/configured"
set +e
"$work/recipe/configured"
status=$?
set -e
test "$status" = 48

sed -i 's/;SCALE=3//' "$work/recipe/recipes/shapes.props"
set +e
$CDC build "$work/recipe/recipe.csproj" -o "$work/recipe/unset" > "$work/errors" 2>&1
status=$?
set -e
test "$status" = 1
grep -q 'config.h.in(4,1): error CD0012' "$work/errors"

sed -i 's/;SHAPES_OFF=/;SHAPES_OFF=;SCALE/' "$work/recipe/recipes/shapes.props"
set +e
$CDC build "$work/recipe/recipe.csproj" -o "$work/recipe/unanswered" > "$work/errors" 2>&1
status=$?
set -e
test "$status" = 1
grep -q 'config.h.in(4,1): error CD0012' "$work/errors"

mkdir -p "$work/draft/shapes/include" "$work/draft/shapes/src"
cp "$work/recipe/recipe.csproj" "$work/draft/draft.csproj"
echo 'static class Program { static void Main() { } }' > "$work/draft/Program.csz"
sed -i 's#<SourceReference[^>]*/>#<SourceReference Include="shapes" Path="shapes" />#' "$work/draft/draft.csproj"
printf '#define SIZED 1\n' > "$work/draft/shapes/include/size.h"
printf '#cmakedefine WIDE\n#define SCALE @SCALE@\n' > "$work/draft/shapes/config.h.in"
echo 'int sized(void) { return 1; }' > "$work/draft/shapes/src/sized.c"
(cd "$work/draft" && $CDC recipe shapes)
grep -q 'Recipe="recipes/shapes.props"' "$work/draft/draft.csproj"
grep -q '<CSource Include="src/sized.c" />' "$work/draft/recipes/shapes.props"
grep -q '<CIncludeDir Include="include" />' "$work/draft/recipes/shapes.props"
grep -q '<CConfigHeader Include="config.h.in" Style="CMake" Header="config.h" Values="WIDE;SCALE" />' "$work/draft/recipes/shapes.props"
set +e
$CDC build "$work/draft/draft.csproj" -o "$work/draft/program" > "$work/errors" 2>&1
status=$?
set -e
test "$status" = 1
grep -q 'config.h.in(1,1): error CD0012' "$work/errors" || { cat "$work/errors"; exit 1; }
sed -i 's/Values="WIDE;SCALE"/Values="WIDE=;SCALE=2"/' "$work/draft/recipes/shapes.props"
$CDC build "$work/draft/draft.csproj" -o "$work/draft/program"
set +e
(cd "$work/draft" && $CDC recipe shapes > "$work/errors" 2>&1)
status=$?
set -e
test "$status" = 1
grep -q 'error CD0001' "$work/errors"
