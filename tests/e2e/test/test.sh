set -euo pipefail

work="$(mktemp -d)"
trap 'rm -rf "$work" obj bin' EXIT

set +e
$CDC test test.csproj > "$work/all" 2> "$work/errors"
status=$?
set -e
test "$status" = 1
grep -v -e '^ ' -e '^panic' -e '^error return trace:' -e '^stack ' "$work/all" > "$work/lines"
diff - "$work/lines" <<'END'
ok Sample.Asserts.Holds
fail Sample.Asserts.Mismatches
assertion failed: expected error Text, got error Number
error: Failed
fail Sample.Asserts.Reports
assertion failed: expected ok, got error Number
error: Failed
fail Sample.Asserts.Unequal
assertion failed: expected a value other than 5
assertion failed: expected null, got 9
assertion failed: expected left, got right
error: Failed
fail Sample.Program.DoesNotPanic
written without panicking
fail Sample.Program.Panics
written before panicking
ok Sample.Program.PanicsAsExpected
fail Sample.Program.PanicsWithOtherText
ok Sample.Program.Parsing.Counts
fail Sample.Program.Parsing.Fails
written before failing
error: Number
ok Sample.Program.Parsing.Passes
ok Sample.Program.Parsing.Skipped
5 passed, 7 failed
END
grep -q '^panic: boom' "$work/all"
grep -q "Asserts.csz:$(grep -n 'Assert.Ok(Fails()).Try' Asserts.csz | cut -d: -f1)" "$work/all"

if [[ -n "${CDELTA_FULL:-}" ]]; then
    for target in aarch64-linux-gnu x86_64-windows-gnu; do
        set +e
        (ulimit -c 0 && WINEDEBUG=-all exec $CDC test test.csproj --target "$target" > "$work/$target" 2>&1)
        status=$?
        set -e
        test "$status" = 1
        grep -qE '^ #0 .*Program\.csz:[0-9]+ in Sample\.Program\.Panics' "$work/$target"
        grep -q '^5 passed, 7 failed' "$work/$target"
    done
fi

$CDC test test.csproj --filter Parsing.Pass > "$work/one"
diff - "$work/one" <<'END'
ok Sample.Program.Parsing.Passes
1 passed, 0 failed
END

$CDC test test.csproj --filter Nothing > "$work/none"
diff - "$work/none" <<'END'
0 passed, 0 failed
END

printf '#!/bin/sh\necho "$3" >> "%s"\nexec "$@"\n' "$work/started" > "$work/runner.sh"
chmod +x "$work/runner.sh"
$CDC test test.csproj --filter Parsing.Pass --runner "$work/runner.sh" > "$work/through"
diff - "$work/through" <<'END'
ok Sample.Program.Parsing.Passes
1 passed, 0 failed
END
diff - "$work/started" <<'END'
Sample.Program.Parsing.Passes
END

$CDC build test.csproj -o "$work/program"
set +e
"$work/program"
status=$?
set -e
test "$status" = 7

mkdir "$work/project"
cp test.csproj Program.csz "$work/project/"
sed -i "s#\.\./\.\./\.\./#$PWD/../../../#; s#<OutputType>Exe</OutputType>#<IsTestProject>true</IsTestProject>#" "$work/project/test.csproj"
$CDC build "$work/project/test.csproj" -o "$work/runner"

"$work/runner" --list > "$work/names"
diff - "$work/names" <<'END'
Sample.Program.DoesNotPanic
Sample.Program.Panics
Sample.Program.PanicsAsExpected
Sample.Program.PanicsWithOtherText
Sample.Program.Parsing.Counts
Sample.Program.Parsing.Fails
Sample.Program.Parsing.Passes
Sample.Program.Parsing.Skipped
END

"$work/runner" --run Sample.Program.Parsing.Passes > /dev/null
set +e
"$work/runner" --run Sample.Program.Missing
status=$?
set -e
test "$status" = 2
sed -i '/^#if TEST/,/^#endif/d' "$work/project/Program.csz"
$CDC build "$work/project/test.csproj" -o "$work/shared"
set +e
"$work/shared" > "$work/single" 2> /dev/null
status=$?
set -e
test "$status" = 1
diff - "$work/single" <<'END'
ok Sample.Program.Parsing.Counts
written before failing
fail Sample.Program.Parsing.Fails
written while passing
ok Sample.Program.Parsing.Passes
skip Sample.Program.Parsing.Skipped
2 passed, 1 failed, 1 skipped
END
