#!/usr/bin/env bash
set -euo pipefail

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$root"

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
        $cdc test "$project" --mode Debug --runner "$root/eng/kcov-run.sh --include-pattern=$package_patterns $cdelta_results/$(basename "$project" .csproj)"
    done

    dotnet reportgenerator \
        "-reports:$compiler_results/**/coverage.cobertura.xml" \
        "-targetdir:$report/compiler" \
        "-reporttypes:Html;TextSummary"

    kcov --merge "$report/cdelta" "$cdelta_results"/*/
} > "$log" 2>&1 || { tail -n 40 "$log" >&2; exit 1; }

coverage_json="$report/cdelta/kcov-merged/coverage.json"
compiler_line="$(grep -m1 'Line coverage' "$report/compiler/Summary.txt" | sed 's/^ *//; s/^Line coverage: //')"
cdelta_line="$(grep -o '"percent_covered": "[0-9.]*"' "$coverage_json" | tail -n1 | grep -o '[0-9.]*"$' | tr -d '"')"

{
    echo "compiler: $compiler_line"
    echo "cdelta: ${cdelta_line}%"
    echo
    echo "compiler projects"
    awk 'NR > 20 && /^[A-Za-z]/ { printf "  %-40s %s\n", $1, $2 }' "$report/compiler/Summary.txt"
    echo
    echo "cdelta namespaces"
    grep -o '"file": "[^"]*"[^}]*' "$coverage_json" | sed -E 's/"file": "([^"]*)".*"covered_lines": "([0-9]+)", "total_lines": "([0-9]+)".*/\1 \2 \3/' |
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
