#!/usr/bin/env bash
set -euo pipefail

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$root"
source eng/dotnet-env.sh

runs="${BENCH_RUNS:-5}"
targets=(x86_64-linux-gnu x86_64-linux-musl x86_64-windows-gnu)
workloads=(many-small reordered growing mixed threads)

work="$(mktemp -d)"
export WINEPREFIX="$work/wine" WINEDEBUG=-all
trap 'wineserver -k 2> /dev/null || true; rm -rf "$work"' EXIT

dotnet build src/CDelta.Cli/CDelta.Cli.csproj > "$work/build.log" 2>&1 \
    || { cat "$work/build.log" >&2; exit 1; }

for target in "${targets[@]}"; do
    program="$work/$target/allocators"
    runner=()
    if [[ "$target" == *windows* ]]; then
        program+=.exe
        runner=(wine)
    fi
    dotnet artifacts/bin/CDelta.Cli/debug/cdc.dll build benchmarks/allocators/allocators.csproj \
        --target "$target" --mode ReleaseFast -o "$program"
    for workload in "${workloads[@]}"; do
        for allocator in c general; do
            for ((run = 0; run < runs; run++)); do
                sample="$("${runner[@]}" "$program" "$workload" "$allocator" | tr -d '\r')"
                echo "$target $workload $allocator $sample" >> "$work/samples"
            done
        done
    done
done

python3 -I - "$work/samples" <<'PY'
import math
import statistics
import sys

TIME_BAR = 1.2
REPORTED_ONLY = {"threads"}
NANOSECONDS_PER_MILLISECOND = 1e6
KIBIBYTES_PER_MEBIBYTE = 1024

samples = {}
for line in open(sys.argv[1], encoding="utf-8"):
    target, workload, allocator, *values = line.split()
    samples.setdefault(target, {}).setdefault(workload, {}).setdefault(allocator, []).append(
        [int(value) for value in values])

for target, workloads in samples.items():
    print(f"\n{target}")
    print(f"{'workload':<12}{'allocator':<10}{'ms':>10}{'peak MiB':>12}{'final MiB':>12}")
    ratios = []
    held = True
    for workload, allocators in workloads.items():
        medians = {}
        for allocator, runs in allocators.items():
            elapsed, peak, final = (statistics.median(column) for column in zip(*runs))
            medians[allocator] = (elapsed, final)
            print(f"{workload:<12}{allocator:<10}{elapsed / NANOSECONDS_PER_MILLISECOND:>10.1f}"
                  f"{peak / KIBIBYTES_PER_MEBIBYTE:>12.1f}{final / KIBIBYTES_PER_MEBIBYTE:>12.1f}")
        if workload in REPORTED_ONLY:
            continue
        ratios.append(medians["general"][0] / medians["c"][0])
        held = held and medians["general"][1] <= medians["c"][1]
    geomean = math.exp(statistics.fmean(math.log(ratio) for ratio in ratios))
    verdict = "pass" if geomean <= TIME_BAR and held else "fail"
    print(f"time, general over c, geometric mean: {geomean:.2f} (bar {TIME_BAR})")
    print(f"final memory of general no more than of c in every workload: {'yes' if held else 'no'}")
    print(f"bar: {verdict}")
PY
