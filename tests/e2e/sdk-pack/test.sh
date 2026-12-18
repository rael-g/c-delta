set -euo pipefail

source ../sdk-common.sh

application
package base Library Sample.Base '    <CSource Include="native/seven.c" />
    <CIncludeDir Include="native" />'
mkdir "$work/base/native"
echo 'int seven(void);' > "$work/base/native/seven.h"
printf '#include "seven.h"\nint seven(void) { return 7; }\n' > "$work/base/native/seven.c"
cat > "$work/base/Base.csz" <<'END'
namespace Sample;

[Import("seven.h")]
static partial class Native
{
}

public static class Base
{
    public static int Seven() => Native.seven();
}
END
cd "$work/base"
packs

package middle Library Sample.Middle '    <PackageReference Include="Sample.Base" Version="1.0.0" />'
echo 'namespace Sample; public static class Middle { public static int Twice() => Base.Seven() * 2; }' > "$work/middle/Middle.csz"
cd "$work/middle"
packs

package consumer Exe Sample.Consumer '    <PackageReference Include="Sample.Middle" Version="1.0.0" />'
echo 'static class Program { static int Main() => Sample.Middle.Twice(); }' > "$work/consumer/Program.csz"
cd "$work/consumer"
set +e
dotnet run > "$work/consumed" 2>&1
status=$?
set -e
test "$status" = 14 || { cat "$work/consumed"; exit 1; }
