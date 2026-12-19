#!/usr/bin/env bash
set -euo pipefail

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$root"
source eng/dotnet-env.sh

report="$root/artifacts/coverage"
compiler_results="$report/.compiler"
cdelta_results="$report/.cdelta"
log="$report/log.txt"
package_patterns="/lib/std/,/packages/"
cdc="dotnet $root/artifacts/bin/CDelta.Cli/debug/cdc.dll"
rm -rf "$report"
mkdir -p "$compiler_results" "$cdelta_results"

{
    dotnet tool restore
    dotnet build CDelta.slnx
    dotnet test CDelta.slnx --no-build --collect:"XPlat Code Coverage" --results-directory "$compiler_results"

    export CDELTA_CLANG="$root/eng/clang-no-pie.sh"

    CDELTA_COVERAGE_DIR="$cdelta_results" CDELTA_MODE=Debug CDELTA_TARGET=native CDELTA_STRICT_C=off \
        dotnet test tests/CDelta.Conformance.Tests --no-build

    for project in lib/std/CDelta.Std.csproj packages/*/*.csproj; do
        [[ -e "$project" ]] || continue
        compgen -G "$(dirname "$project")/*.csz" > /dev/null || continue
        $cdc test "$project" --mode Debug --runner "$root/eng/kcov-run.sh --include-pattern=$package_patterns $cdelta_results/$(basename "$project" .csproj)"
    done

    dotnet reportgenerator \
        "-reports:$compiler_results/**/coverage.cobertura.xml" \
        "-targetdir:$report/compiler" \
        "-reporttypes:Html;TextSummary"

    kcov --merge "$report/cdelta" "$cdelta_results"/*/
    kcov --merge "$report/std" "$cdelta_results"/CDelta.Std.*/
} > "$log" 2>&1 || { tail -n 40 "$log" >&2; exit 1; }

compiler_line="$(grep -m1 'Line coverage' "$report/compiler/Summary.txt" | sed 's/^ *//; s/^Line coverage: //')"

files="$(python3 -I "$root/eng/coverage-files.py" "$report/cdelta/kcov-merged/cobertura.xml")"
cdelta_line="$(echo "$files" | LC_ALL=C awk '{ covered += $2; total += $3 } END { printf "%.2f", 100 * covered / total }')"

{
    echo "compiler: $compiler_line"
    echo "cdelta: ${cdelta_line}%"
    echo
    echo "compiler projects"
    awk 'NR > 20 && /^[A-Za-z]/ { printf "  %-40s %s\n", $1, $2 }' "$report/compiler/Summary.txt"
    echo
    echo "cdelta namespaces"
    echo "$files" |
        LC_ALL=C awk '
            {
                path = $1
                if (path ~ /\/lib\/std\//) { sub(/.*\/lib\/std\//, "", path); prefix = "Std" }
                else if (path ~ /\/packages\//) { sub(/.*\/packages\//, "", path); prefix = path; sub(/\/.*/, "", prefix); sub(/^[^\/]*\//, "", path) }
                else next
                n = split(path, parts, "/")
                name = prefix
                for (i = 1; i < n; i++) name = name "." parts[i]
                covered[name] += $2; total[name] += $3
            }
            END { for (name in total) printf "  %-40s %5.1f%%\n", name, 100 * covered[name] / total[name] }' | sort
} > "$report/summary.txt"
cat "$report/summary.txt"

if [[ -n "${GITHUB_STEP_SUMMARY:-}" ]]; then
    { echo '```'; cat "$report/summary.txt"; echo '```'; } >> "$GITHUB_STEP_SUMMARY"
fi

if ! unreached="$(python3 -I "$root/eng/reach-types.py" "$root" "$report/std/kcov-merged/cobertura.xml")"; then
    echo "public types of the std not reached by its own tests:" >&2
    echo "$unreached" | sed 's/^/  /' >&2
    exit 1
fi

floor_file="$root/eng/coverage-floor.txt"
parts="$report/parts.txt"
{
    echo "compiler ${compiler_line%%%*}"
    echo "$files" | LC_ALL=C awk '
        /\/lib\/std\// { covered["Std"] += $2; total["Std"] += $3; next }
        /\/packages\// { name = $1; sub(/.*\/packages\//, "", name); sub(/\/.*/, "", name); covered[name] += $2; total[name] += $3 }
        END { for (name in total) printf "%s %.1f\n", name, int(1000 * covered[name] / total[name]) / 10 }' | sort
} > "$parts"

touch "$floor_file"
LC_ALL=C awk '
    NR == FNR { floor[$1] = $2; next }
    {
        part = $1; figure = $2
        if (!(part in floor)) { floor[part] = figure; print "floor " part " set to " figure "%" > "/dev/stderr" }
        else if (figure + 0 < floor[part] + 0) { print "coverage of " part " fell to " figure "% below its floor of " floor[part] "%" > "/dev/stderr"; failed = 1 }
        else if (figure + 0 > floor[part] + 0) { print "floor " part " raised from " floor[part] "% to " figure "%" > "/dev/stderr"; floor[part] = figure }
    }
    END {
        for (part in floor) printf "%s %s\n", part, floor[part] > "'"$floor_file"'.new"
        exit failed
    }' "$floor_file" "$parts" || { rm -f "$floor_file.new"; exit 1; }
LC_ALL=C sort "$floor_file.new" > "$floor_file"
rm -f "$floor_file.new"
