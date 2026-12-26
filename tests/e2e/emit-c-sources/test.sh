set -euo pipefail

work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
sdk="$(cd ../../../sdk/CDelta.Sdk/Sdk && pwd)"
cc="${CC:-clang}"

mkdir -p "$work/base/include" "$work/library/native/include" "$work/library/native/with space"
cat > "$work/base/base.csproj" <<END
<Project>
  <Import Project="$sdk/Sdk.props" />
  <PropertyGroup><OutputType>Library</OutputType></PropertyGroup>
  <ItemGroup>
    <CIncludeDir Include="include" />
    <CDefine Include="BASE_VALUE" Value="30" />
    <CSource Include="base.c" />
  </ItemGroup>
  <Import Project="$sdk/Sdk.targets" />
</Project>
END
echo 'int base_value(void);' > "$work/base/include/base.h"
cat > "$work/base/base.c" <<'END'
#include "base.h"
#ifdef LIBRARY_VALUE
#define LEAKED_MACRO 100
#else
#define LEAKED_MACRO 0
#endif
#if __has_include("native.h")
#define LEAKED_DIRECTORY 1000
#else
#define LEAKED_DIRECTORY 0
#endif
int base_value(void) { return BASE_VALUE + LEAKED_MACRO + LEAKED_DIRECTORY; }
END
echo 'public static class Base { }' > "$work/base/base.csz"

cat > "$work/library/library.csproj" <<END
<Project>
  <Import Project="$sdk/Sdk.props" />
  <PropertyGroup><OutputType>Library</OutputType></PropertyGroup>
  <ItemGroup>
    <ProjectReference Include="../base/base.csproj" />
    <CIncludeDir Include="native/include" />
    <CDefine Include="LIBRARY_VALUE" Value="12" />
    <CDefine Include="LIBRARY_NAME" Value="&quot;library&quot;" />
    <AsmSource Include="native/offset.S" Flags="-DASM_FLAG=3" />
    <CSource Include="native/with space/spaced.c" />
    <CSource Include="native/library.c" Flags="-DLIBRARY_FLAG=9 -DLIBRARY_SECOND_FLAG=4" />
  </ItemGroup>
  <Import Project="$sdk/Sdk.targets" />
</Project>
END
echo 'int library_value(void);' > "$work/library/native/include/native.h"
cat > "$work/library/native/offset.S" <<'END'
    .text
    .globl asm_offset
    .type asm_offset, @function
asm_offset:
    movl $(LIBRARY_VALUE - 12 + ASM_FLAG - 3), %eax
    ret
    .size asm_offset, .-asm_offset
    .section .note.GNU-stack,"",@progbits
END
echo 'int spaced_value(void) { return 0; }' > "$work/library/native/with space/spaced.c"
cat > "$work/library/native/library.c" <<'END'
#include "base.h"
#include "native.h"
#ifndef LIBRARY_FLAG
#define LIBRARY_FLAG 0
#endif
#ifndef LIBRARY_SECOND_FLAG
#define LIBRARY_SECOND_FLAG 0
#endif
int asm_offset(void);
int spaced_value(void);
int library_value(void) { return base_value() + LIBRARY_VALUE + (int)sizeof(LIBRARY_NAME) - (int)sizeof("library") + LIBRARY_FLAG - LIBRARY_SECOND_FLAG - 5 + asm_offset() + spaced_value(); }
END
cat > "$work/library/api.csz" <<'END'
using CDelta;

[Import("native.h")]
static partial class Native { }

public static class Api
{
    [Export("library_answer")]
    public static int Answer() => Native.library_value();
}
END
cat > "$work/consumer.c" <<'END'
#include <library.h>
#include <stdio.h>
int main(void) { printf("%d\n", library_answer()); return 0; }
END
cat > "$work/CMakeLists.txt" <<'END'
cmake_minimum_required(VERSION 3.15)
project(consumer C)
add_subdirectory(library/obj/cdelta library-build)
add_executable(consumer consumer.c)
target_link_libraries(consumer PRIVATE library::library)
END

$CDC build "$work/library/library.csproj" --emit-c -o "$work/prefix"
"$cc" "$work/consumer.c" -I"$work/prefix/include" "$work/prefix/lib/liblibrary.a" -o "$work/direct"
cmake -S "$work" -B "$work/build" -DCMAKE_C_COMPILER="$cc" > /dev/null
cmake --build "$work/build" > "$work/build.log" 2>&1 || { cat "$work/build.log" >&2; exit 1; }
direct="$("$work/direct")"
emitted="$("$work/build/consumer")"
[[ "$direct" == 42 && "$emitted" == 42 ]] || { echo "cdc build answered $direct, the emitted CMake project $emitted" >&2; exit 1; }
