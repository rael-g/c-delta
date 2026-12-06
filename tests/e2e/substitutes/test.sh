set -euo pipefail

work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
export XDG_CACHE_HOME="$work/cache"
sdk="$(cd ../../../sdk/CDelta.Sdk/Sdk && pwd)"
package="$(cd ../../../packages/CDelta.Testing.Substitutes && pwd)"

project() {
    mkdir -p "$work/$1"
    cat > "$work/$1/$1.csproj" <<PROJECT
<Project>
  <Import Project="$sdk/Sdk.props" />
  <PropertyGroup><OutputType>Exe</OutputType></PropertyGroup>
  <ItemGroup><ProjectReference Include="$package/CDelta.Testing.Substitutes.csproj" /></ItemGroup>
  <Import Project="$sdk/Sdk.targets" />
</Project>
PROJECT
    cat > "$work/$1/Program.cs"
}

project unsupported <<'SOURCE'
using CDelta.Testing.Substitutes;

[Substitute<int>]
partial struct FakeInt;

static class Program
{
    [Test]
    static void Nothing()
    {
    }
}
SOURCE
set +e
$CDC test "$work/unsupported/unsupported.csproj" > "$work/unsupported.out" 2>&1
status=$?
set -e
test "$status" = 1 || { cat "$work/unsupported.out"; exit 1; }
grep -q 'SUB0001' "$work/unsupported.out" || { cat "$work/unsupported.out"; exit 1; }
