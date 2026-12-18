set -euo pipefail

source ../sdk-common.sh

application
cat > Program.csz <<'END'
static class Program
{
    static int Main() => 7;

    [Test]
    static void Holds()
    {
    }
}
END

dotnet build > "$work/build" 2>&1 || { cat "$work/build"; exit 1; }
test -n "$(find bin/Debug \( -name my-app -o -name my-app.exe \) -type f)"
test -f packages.lock.json
dotnet restore --locked-mode > "$work/locked" 2>&1 || { cat "$work/locked"; exit 1; }

set +e
dotnet run --no-build > "$work/run" 2>&1
status=$?
set -e
test "$status" = 7 || { cat "$work/run"; exit 1; }

dotnet test > "$work/test" 2>&1 || { cat "$work/test"; exit 1; }
grep -q '1 passed, 0 failed' "$work/test" || { cat "$work/test"; exit 1; }

dotnet build -c Release > "$work/release" 2>&1 || { cat "$work/release"; exit 1; }
test -n "$(find bin/Release \( -name my-app -o -name my-app.exe \) -type f)"

echo 'static class Program { static void Main() { object boxed = 1; } }' > Program.csz
set +e
dotnet build > "$work/rejected" 2>&1
status=$?
set -e
test "$status" != 0
grep -q 'error CD1' "$work/rejected" || { cat "$work/rejected"; exit 1; }

echo 'static class Program { static void Main() { } }' > Program.csz
dotnet msbuild -t:Compile -p:DesignTimeBuild=true -p:SkipCompilerExecution=true -p:ProvideCommandLineArgs=true -getItem:CscCommandLineArgs > "$work/design" 2>&1 || { cat "$work/design"; exit 1; }
grep -q 'CDelta.Corelib.dll' "$work/design" || { cat "$work/design"; exit 1; }
! grep -qE '/analyzer:[^"]*CDelta' "$work/design" || { cat "$work/design"; exit 1; }
