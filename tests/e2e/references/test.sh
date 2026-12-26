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
if grep -q 'lib_value' "$work/app.h"; then echo "app.h declares lib_value" >&2; exit 1; fi
grep -q '^#ifndef lib_lib_x5Fcolor_V1_H$' "$work/app.h"
grep -q '^#ifndef lib_lib_x5Fpoint_V1_H$' "$work/app.h"
printf '#include "app.h"\n#include "app.h"\nint main(void) { lib_point p = { 1, Red }; return p.X - 1; }\n' > "$work/consumer.c"
"${CC:-clang}" -std=c11 -Werror -fsyntax-only -I"$work" "$work/consumer.c" 2> "$work/consumer.log" || { cat "$work/app.h" "$work/consumer.log"; exit 1; }

$CDC test tests/tests.csproj > "$work/tests"
diff - "$work/tests" <<'END'
ok AnswerTests.Answers
1 passed, 0 failed
END
