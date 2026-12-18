set -euo pipefail

work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
sdk="$(cd ../../../sdk/CDelta.Sdk/Sdk && pwd)"
app="$work/app"
export XDG_CACHE_HOME="$work/cache"
cache="$app/obj/cdelta"

mkdir -p "$app/include"
cat > "$app/app.csproj" <<END
<Project>
  <Import Project="$sdk/Sdk.props" />
  <ItemGroup>
    <CSource Include="answer.c" />
    <CIncludeDir Include="include" />
  </ItemGroup>
  <Import Project="$sdk/Sdk.targets" />
</Project>
END
printf '#define ANSWER %s\nint answer(void);\n' 1 > "$app/include/answer.h"
printf '#include "answer.h"\nint answer(void) { return ANSWER; }\n' > "$app/answer.c"

edit() {
    printf '#define ANSWER %s\nint answer(void);\n' "$1" > "$app/include/answer.h"
    cat > "$app/main.csz" <<END
[Import("answer.h", Only = ["answer"])]
static unsafe partial class A { }

static class Program
{
    static int Main() => A.answer() + $1;
}
END
}

build() {
    $CDC build "$app/app.csproj" --mode "$1" -o "$work/program-$1" > "$work/log" 2>&1 || { cat "$work/log"; exit 1; }
}

entries() {
    find "$cache/$1" -mindepth 1 -maxdepth 1 | wc -l
}

edit 1
build Debug
imports="$(entries imports-cache)"
test "$imports" -ge 1
test "$(find "$XDG_CACHE_HOME/cdelta/verdicts" -type f ! -name ".*" | wc -l)" -ge 1
test "$(find "$XDG_CACHE_HOME/cdelta/objects" -mindepth 1 -maxdepth 1 | wc -l)" -ge 3

for change in 2 3 4; do
    edit "$change"
    build Debug
    test "$(entries imports-cache)" = "$imports" || { echo "imports-cache grew"; exit 1; }
done

build ReleaseFast
verdicts="$(find "$XDG_CACHE_HOME/cdelta/verdicts" -type f ! -name ".*" | wc -l)"
for change in 5 6; do
    edit "$change"
    build Debug
    build ReleaseFast
    test "$(entries imports-cache)" = "$imports" || { echo "imports-cache grew"; exit 1; }
done
test "$(find "$XDG_CACHE_HOME/cdelta/verdicts" -type f ! -name ".*" | wc -l)" = "$verdicts" || { echo "verdicts grew"; exit 1; }
