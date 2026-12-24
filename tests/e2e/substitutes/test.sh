set -euo pipefail

work="$(mktemp -d)"
trap 'rm -rf "$work" obj bin' EXIT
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
    cat > "$work/$1/Program.csz"
}

panics() {
    set +e
    $CDC run "$work/$1/$1.csproj" > "$work/$1.out" 2>&1
    status=$?
    set -e
    test "$status" != 0 || { cat "$work/$1.out"; exit 1; }
    grep -q "$2" "$work/$1.out" || { cat "$work/$1.out"; exit 1; }
}

$CDC test app.csproj > "$work/interface" 2> "$work/warnings" || { cat "$work/interface" "$work/warnings"; exit 1; }
test ! -s "$work/warnings" || { cat "$work/warnings"; exit 1; }
diff - "$work/interface" <<'END'
ok DeviceTests.AnswersDefaultUntilConfigured
ok DeviceTests.CallsAreOrderedAcrossSlots
ok DeviceTests.FailedChecksPanic
ok DeviceTests.HandlerSetsOutParameters
ok DeviceTests.IndexWithoutCallsPanics
ok DeviceTests.InterfaceValueReachesReferenceParameters
ok DeviceTests.LastWithoutCallsPanics
ok DeviceTests.OverloadsKeepTheirOwnSlots
ok DeviceTests.ReturnsAndMatchers
ok DeviceTests.SequenceRepeatsItsLastValue
ok ImportedTableTests.ImportedTableIsSubstituted
ok NestedTests.NestedSubstituteWorks
ok OpaqueTests.OpaquePointersPassThroughATable
ok OpaqueTests.OpaquePointersPassThroughAnInterface
ok TableTests.ApiWithoutInitPanics
ok TableTests.ContextIsTheSubstitute
ok TableTests.ExhaustedPoolPanics
ok TableTests.SlotsWithAWayBackNeedNoInit
ok TableTests.SlotsWithoutAWayBackUseThePool
ok TableTests.TwoLiveSubstitutesShareThePool
ok TableTests.WayBackSlotsOfAMixedTableWork
21 passed, 0 failed
END

project times <<'SOURCE'
using CDelta.Testing.Substitutes;

static class Program
{
    static void Main()
    {
        var log = new CallLog();
        log.Record(4);
        log.Times("Slot"u8, 2);
    }
}
SOURCE
panics times 'Slot: expected 2 calls, received 1'

project never <<'SOURCE'
using CDelta.Testing.Substitutes;

static class Program
{
    static void Main()
    {
        var log = new CallLog();
        log.Record(4);
        log.Never("Slot"u8);
    }
}
SOURCE
panics never 'Slot: expected no calls, received 1'

project atleast <<'SOURCE'
using CDelta.Testing.Substitutes;

static class Program
{
    static void Main() => new CallLog().AtLeast("Slot"u8, 1);
}
SOURCE
panics atleast 'Slot: expected at least 1 calls, received 0'

project last <<'SOURCE'
using CDelta.Testing.Substitutes;

static class Program
{
    static void Main() => _ = new CallLog().LastPosition("Slot"u8, 4);
}
SOURCE
panics last 'Slot: expected a last call, received 0 calls'

project inorder <<'SOURCE'
using CDelta.Testing.Substitutes;

static class Program
{
    static void Main()
    {
        var first = new CallLog();
        var second = new CallLog();
        first.Record(4);
        second.Record(4);
        first.Record(4);
        Substitutes.InOrder([first.Order("First"u8), second.Order("Second"u8)]);
    }
}
SOURCE
panics inorder 'InOrder: First was called after Second started'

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

project reserved <<'SOURCE'
using CDelta.Testing.Substitutes;

interface IBad
{
    void When();
}

[Substitute<IBad>]
partial struct FakeBad;

static class Program
{
    [Test]
    static void Nothing()
    {
    }
}
SOURCE
set +e
$CDC test "$work/reserved/reserved.csproj" > "$work/reserved.out" 2>&1
status=$?
set -e
test "$status" = 1 || { cat "$work/reserved.out"; exit 1; }
grep -q 'SUB0001.*collides' "$work/reserved.out" || { cat "$work/reserved.out"; exit 1; }

project outside <<'SOURCE'
using CDelta.Testing.Substitutes;

interface IClock
{
    int Now();
}

[Substitute<IClock>]
partial struct FakeClock;

static class Program
{
    static void Main()
    {
        var clock = new FakeClock();
        clock.When.Now.Returns(1);
    }
}
SOURCE
set +e
$CDC build "$work/outside/outside.csproj" > "$work/outside.out" 2>&1
status=$?
set -e
test "$status" = 1 || { cat "$work/outside.out"; exit 1; }
grep -q 'Program.csz(9,16): error SUB0002: a substitute exists only in test builds$' "$work/outside.out" || { cat "$work/outside.out"; exit 1; }
test "$(grep -c ' error ' "$work/outside.out")" = 1 || { cat "$work/outside.out"; exit 1; }
