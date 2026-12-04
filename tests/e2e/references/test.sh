set -euo pipefail

work="$(mktemp -d)"
trap 'rm -rf "$work" */obj */bin cycle/*/obj cycle/*/bin' EXIT

$CDC build app/app.csproj -o "$work/program"
set +e
"$work/program"
status=$?
set -e
test "$status" = 7
grep -q 'app_value' "$work/app.h"
! grep -q 'lib_value' "$work/app.h"
grep -q '^#ifndef lib_lib_x5Fcolor_V1_H$' "$work/app.h"
grep -q '^#ifndef lib_lib_x5Fpoint_V1_H$' "$work/app.h"
printf '#include "app.h"\n#include "app.h"\nint main(void) { lib_point p = { 1, Red }; return p.X - 1; }\n' > "$work/consumer.c"
"${CC:-clang}" -std=c11 -Werror -fsyntax-only -I"$work" "$work/consumer.c" 2> "$work/consumer.log" || { cat "$work/app.h" "$work/consumer.log"; exit 1; }

$CDC test tests/tests.csproj > "$work/tests"
diff - "$work/tests" <<'END'
ok AnswerTests.Answers
1 passed, 0 failed
END

dotnet build tests/tests.csproj > "$work/build" 2>&1 || { cat "$work/build"; exit 1; }
test -n "$(find lib/bin -name 'liblib.a')"
dotnet test tests/tests.csproj > "$work/dotnet-test" 2>&1 || { cat "$work/dotnet-test"; exit 1; }
grep -q '1 passed, 0 failed' "$work/dotnet-test" || { cat "$work/dotnet-test"; exit 1; }
set +e
(cd app && dotnet run > "$work/run" 2>&1)
status=$?
set -e
test "$status" = 7 || { cat "$work/run"; exit 1; }
rm -rf */obj */bin

cp -r lib middle app "$work/"
sdk="$(cd ../../../sdk/CDelta.Sdk/Sdk && pwd)"
sed -i "s#\.\./\.\./\.\./\.\./sdk/CDelta.Sdk/Sdk#$sdk#" "$work"/*/*.csproj
sed -i 's/Numbers.Double(21)/Numbers.Double(21) + Numbers.Hidden()/' "$work/app/Program.cs"
set +e
$CDC build "$work/app/app.csproj" > "$work/internal" 2>&1
status=$?
set -e
test "$status" = 1
grep -q 'CS0117\|CS0122' "$work/internal" || { cat "$work/internal"; exit 1; }

set +e
$CDC build cycle/b/b.csproj > "$work/cycle" 2>&1
status=$?
set -e
test "$status" = 1
grep -q 'cycle' "$work/cycle" || { cat "$work/cycle"; exit 1; }
