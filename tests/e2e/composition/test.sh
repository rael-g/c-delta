set -euo pipefail

source ../sdk-common.sh
sdk="$(cd ../../../sdk/CDelta.Sdk/Sdk && pwd)"
package="$(cd ../../../packages/CDelta.Composition && pwd)"

project() {
    mkdir -p "$work/$1"
    cat > "$work/$1/$1.csproj" <<PROJECT
<Project>
  <Import Project="$sdk/Sdk.props" />
  <PropertyGroup><OutputType>Exe</OutputType></PropertyGroup>
  <ItemGroup><ProjectReference Include="$package/CDelta.Composition.csproj" /></ItemGroup>
  <Import Project="$sdk/Sdk.targets" />
</Project>
PROJECT
    cat > "$work/$1/Program.csz"
}

refuses() {
    set +e
    $CDC build "$work/$1/$1.csproj" > "$work/$1.out" 2>&1
    status=$?
    set -e
    test "$status" != 0 || { cat "$work/$1.out"; exit 1; }
    grep -q "$2" "$work/$1.out" || { cat "$work/$1.out"; exit 1; }
}

$CDC test app.csproj > "$work/tests" 2> "$work/warnings" || { cat "$work/tests" "$work/warnings"; exit 1; }
test ! -s "$work/warnings" || { cat "$work/warnings"; exit 1; }
diff - "$work/tests" <<'END'
ok CompositionTests.BoundTypeIsSharedByEveryParameter
ok CompositionTests.ConstructorWithTheMostParametersIsUsed
ok CompositionTests.FactoryBuildsANewInstanceEachTime
ok CompositionTests.InterfaceIsBoundToItsImplementation
ok CompositionTests.RootIsAReferenceToTheService
ok CompositionTests.TransientGivesEachParameterItsOwnInstance
ok CompositionTests.UnsatisfiedParametersBecomeConstructorParameters
7 passed, 0 failed
END

project notstruct <<'SOURCE'
using CDelta.Composition;

interface ILog { }

[Composition]
[Root<ILog>]
ref partial struct Services;

static class Program { static void Main() { } }
SOURCE
refuses notstruct 'COMP0001.*not a struct'

project outparameter <<'SOURCE'
using CDelta.Composition;

struct Needs
{
    public Needs(out int value) { value = 1; }
}

[Composition]
[Root<Needs>]
ref partial struct Services;

static class Program { static void Main() { } }
SOURCE
refuses outparameter 'COMP0001.*out parameter.*constructor of Needs'

project tied <<'SOURCE'
using CDelta.Composition;

struct Needs
{
    public Needs(int first, long second) { }
    public Needs(long first, int second) { }
}

[Composition]
[Root<Needs>]
ref partial struct Services;

static class Program { static void Main() { } }
SOURCE
refuses tied 'COMP0001.*two constructors have the most parameters'

project twobinds <<'SOURCE'
using CDelta.Composition;

interface ILog { }
struct First : ILog { }
struct Second : ILog { }

[Composition]
[Bind<ILog, First>]
[Bind<ILog, Second>]
[Root<First>]
ref partial struct Services;

static class Program { static void Main() { } }
SOURCE
refuses twobinds 'COMP0001.*two Bind name the same service'

project circular <<'SOURCE'
using CDelta.Composition;

struct Left
{
    public Left(Right right) { }
}

struct Right
{
    public Right(Left left) { }
}

[Composition]
[Bind<Left, Left>]
[Bind<Right, Right>]
[Root<Left>]
ref partial struct Services;

static class Program { static void Main() { } }
SOURCE
refuses circular 'COMP0001.*circular.*chain: Left -> Right'

project refinterface <<'SOURCE'
using CDelta.Composition;

interface ILog { }
struct Log : ILog { }

struct Needs
{
    public Needs(ref ILog log) { }
}

[Composition]
[Bind<ILog, Log>]
[Root<Needs>]
ref partial struct Services;

static class Program { static void Main() { } }
SOURCE
refuses refinterface 'COMP0001.*ref or in parameter of an interface type'

leaving() {
    project "$1" <<SOURCE
using CDelta.Composition;

$2

[Composition]
ref partial struct Services;

static class Program
{
    static void Main()
    {
$3
    }
}
SOURCE
    refuses "$1" "COMP0002"
}

leaving asparameter 'static class Use { public static void Take(in Services services) { } }' '        var services = new Services();'
leaving asfield 'ref struct Holder { public Services Inner; }' '        var services = new Services();'
leaving asreturn 'static class Make { public static Services Create() => new Services(); }' '        var services = new Services();'
leaving astypeargument 'static class Generic { public static void Take<T>() where T : allows ref struct { } }' '        Generic.Take<Services>();'

project captured <<'SOURCE'
using CDelta.Composition;

[Composition]
ref partial struct Services;

static class Program
{
    static void Main()
    {
        var services = new Services();
        Action capture = () => { var again = services; };
        capture();
    }
}
SOURCE
refuses captured 'CS8175'

application
package composition Library CDelta.Composition ''
cp "$package"/*.csz "$work/composition/"
(cd "$work/composition" && packs)
cat > "$work/my-app/Program.csz" <<'SOURCE'
using CDelta.Composition;

struct Greeter
{
    public int Answer;

    public Greeter(int answer)
    {
        Answer = answer;
    }
}

[Composition]
[Root<Greeter>]
ref partial struct Services;

static class Program
{
    static int Main()
    {
        var services = new Services(42);
        return services.Greeter().Answer;
    }
}
SOURCE
cd "$work/my-app"
$CDC add CDelta.Composition@1.0.0 > "$work/add" 2>&1 || { cat "$work/add"; exit 1; }
grep -q '<PackageReference Include="CDelta.Composition" Version="1.0.0" />' my-app.csproj
set +e
dotnet run > "$work/consumer.log" 2>&1
status=$?
set -e
test "$status" = 42 || { cat "$work/consumer.log"; exit 1; }
