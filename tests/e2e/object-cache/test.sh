set -euo pipefail

work="$(mktemp -d)"
export XDG_CACHE_HOME="$work/cache"
trap 'rm -rf "$work"' EXIT
sdk="$(cd ../../../sdk/CDelta.Sdk/Sdk && pwd)"

mkdir -p "$work/app/include"
cat > "$work/app/app.csproj" <<END
<Project>
  <Import Project="$sdk/Sdk.props" />
  <ItemGroup>
    <CSource Include="answer.c" />
    <CIncludeDir Include="include" />
  </ItemGroup>
  <Import Project="$sdk/Sdk.targets" />
</Project>
END
cat > "$work/app/main.csz" <<'END'
using System.Runtime.InteropServices;

static class Program
{
    [DllImport("c")]
    private static extern int answer();

    static int Main() => answer();
}
END
echo '#define ANSWER 41' > "$work/app/include/answer value.h"
printf '#include "answer value.h"\nint answer(void) { return ANSWER; }\n' > "$work/app/answer.c"

builds() {
    $CDC build "$work/app/app.csproj" -o "$work/program" --verbose 2> "$work/log" || { cat "$work/log"; exit 1; }
    set +e
    "$work/program"
    status=$?
    set -e
    test "$status" = "$1"
    test "$(grep -c -- ' -c .*\.c ' "$work/log")" = "$2" || { cat "$work/log"; exit 1; }
}

builds 41 3
builds 41 0
echo '#define ANSWER 42' > "$work/app/include/answer value.h"
builds 42 1
builds 42 0
for object in "$XDG_CACHE_HOME"/cdelta/objects/*/object; do
    printf 'x' >> "$object"
done
builds 42 3
