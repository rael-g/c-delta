set -euo pipefail

work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
sdk="$(cd ../../../sdk/CDelta.Sdk/Sdk && pwd)"
cc="${CC:-clang}"

mkdir -p "$work/library/native/include" "$work/ctype"
cat > "$work/library/library.csproj" <<END
<Project>
  <Import Project="$sdk/Sdk.props" />
  <PropertyGroup><OutputType>Library</OutputType></PropertyGroup>
  <ItemGroup>
    <CIncludeDir Include="native/include" />
    <CSource Include="native/native.c" />
  </ItemGroup>
  <Import Project="$sdk/Sdk.targets" />
</Project>
END
echo 'int native_value(void);' > "$work/library/native/include/library.h"
echo 'int native_value(void) { return 42; }' > "$work/library/native/native.c"
cat > "$work/library/api.csz" <<'END'
using CDelta;

[Import("library.h")]
static partial class Native { }

public static class Api
{
    [Export("library_answer")]
    public static int Answer() => Native.native_value();
}
END
cat > "$work/consumer.c" <<'END'
#include <library.h>
int main(void) { return library_answer() == 42 ? 0 : 1; }
END
cat > "$work/CMakeLists.txt" <<'END'
cmake_minimum_required(VERSION 3.15)
project(consumer C)
add_subdirectory(library/obj/cdelta library-build)
add_executable(consumer consumer.c)
target_link_libraries(consumer PRIVATE library::library)
END

cat > "$work/ctype/ctype.csz" <<'END'
using CDelta;

[Import("ctype.h")]
static partial class Ctype { }

static class Program
{
    [Export("ctype_upper")]
    public static int Upper(int c) => Ctype.toupper(c);

    static int Main() => Upper(97) == 65 ? 0 : 1;
}
END

$CDC build "$work/library/library.csproj" --emit-c
cmake -S "$work" -B "$work/build" -DCMAKE_C_COMPILER="$cc" > /dev/null
cmake --build "$work/build" > "$work/build.log" 2>&1 || { cat "$work/build.log" >&2; exit 1; }
"$work/build/consumer"

$CDC build "$work/ctype/ctype.csz" -o "$work/ctype/program"
"$work/ctype/program"

refused() {
    at="$1"
    shift
    set +e
    $CDC build "$@" -o "$work/refused-out" 2> "$work/errors"
    status=$?
    set -e
    test "$status" = 1
    grep -qxF "$at: error CD6025: the export header would have to include a C header of its own name; rename the header or the package" "$work/errors" || { cat "$work/errors" >&2; exit 1; }
    grep -qxF "$at: note: header $header" "$work/errors" || { cat "$work/errors" >&2; exit 1; }
}

header=ctype.h
refused "$work/ctype/ctype.csz(3,2)" "$work/ctype/ctype.csz" --emit-c

header=library.h
mkdir -p "$work/type/native/include" "$work/implemented/native/include"
for case in type implemented; do
    sed '/CSource/d' "$work/library/library.csproj" > "$work/$case/library.csproj"
done
echo 'typedef struct { int x; } point;' > "$work/type/native/include/library.h"
cat > "$work/type/api.csz" <<'END'
using CDelta;

[Import("library.h")]
public static partial class Native { }

public static class Api
{
    [Export("library_x")]
    public static int X(Native.point p) => p.x;
}
END
refused "$work/type/api.csz(3,2)" "$work/type/library.csproj"

echo 'int library_answer(void);' > "$work/implemented/native/include/library.h"
cat > "$work/implemented/api.csz" <<'END'
using CDelta;

[Import("library.h")]
static partial class Native { }

public static class Api
{
    [Export("library_answer")]
    public static int Answer() => 42;
}
END
refused "$work/implemented/api.csz(3,2)" "$work/implemented/library.csproj"
