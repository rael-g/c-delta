set -euo pipefail

work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
sdk="$(cd ../../../sdk/CDelta.Sdk/Sdk && pwd)"

cat > "$work/app.csproj" <<END
<Project>
  <Import Project="$sdk/Sdk.props" />
  <PropertyGroup>
    <LinkLibC>false</LinkLibC>
    <EntrySymbol>start</EntrySymbol>
    <CDeltaTarget>x86_64-linux-gnu</CDeltaTarget>
    <CToolchain>clang</CToolchain>
  </PropertyGroup>
  <ItemGroup>
    <CSource Include="start.c" />
  </ItemGroup>
  <Import Project="$sdk/Sdk.targets" />
</Project>
END
cat > "$work/main.csz" <<'END'
using CDelta;

static class Program
{
#if LINK_LIBC
    [Export("answer")]
    public static int Answer() => 1;
#else
    [Export("answer")]
    public static int Answer() => Builtin.LinkLibC ? 2 : 42;
#endif
}
END
cat > "$work/start.c" <<'END'
int answer(void);

__attribute__((force_align_arg_pointer)) void start(void)
{
    register long number __asm__("rax") = 60;
    register long status __asm__("rdi") = answer();
    __asm__ volatile("syscall" : : "r"(number), "r"(status));
    __builtin_unreachable();
}
END

$CDC build "$work/app.csproj" -o "$work/program"
set +e
"$work/program"
status=$?
set -e
test "$status" = 42
test -z "$(nm -u "$work/program")"
if test -e "$work/obj/cdelta/app.libc.c"; then echo "app.libc.c was generated" >&2; exit 1; fi
