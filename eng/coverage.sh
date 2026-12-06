#!/usr/bin/env bash
set -euo pipefail

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$root"

report="$root/artifacts/coverage"
compiler_results="$report/.compiler"
cdelta_results="$report/.cdelta"
rm -rf "$report"
mkdir -p "$compiler_results" "$cdelta_results"

dotnet tool restore
dotnet build CDelta.slnx
dotnet test CDelta.slnx --no-build --collect:"XPlat Code Coverage" --results-directory "$compiler_results"

CDELTA_COVERAGE_DIR="$cdelta_results" CDELTA_MODE=Debug CDELTA_TARGET=native CDELTA_STRICT_C=off \
    dotnet test tests/CDelta.Conformance.Tests --no-build

dotnet reportgenerator \
    "-reports:$compiler_results/**/coverage.cobertura.xml" \
    "-targetdir:$report/compiler" \
    "-reporttypes:Html;TextSummary"

kcov --merge "$report/cdelta" "$cdelta_results"/*/

compiler_line="$(grep -m1 'Line coverage' "$report/compiler/Summary.txt" | sed 's/^ *//')"
cdelta_line="$(grep -o '"percent_covered": "[0-9.]*"' "$report/cdelta/kcov-merged/coverage.json" | tail -n1 | grep -o '[0-9.]*"$' | tr -d '"')"
{
    echo "compiler: $compiler_line"
    echo "cdelta: Line coverage: ${cdelta_line}%"
} > "$report/summary.txt"
cat "$report/summary.txt"
