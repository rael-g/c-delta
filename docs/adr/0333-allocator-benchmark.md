# 333. Allocator benchmark

Date: 2026-12-23

## Status

Accepted

Amends [295. General allocator](0295-general-allocator.md)

## Context

D295 accepts `GeneralAllocator` against `Heap.C()` by a benchmark kept in the repository, without
saying where it lives, what it runs or what passes.

## Decision

The allocator benchmark is a CΔ program run by hand, with a fixed bar. Timings on a shared CI runner
vary more than the difference being measured, so the benchmark is not a CI job: it is the CΔ project
`benchmarks/allocators/`, run by `eng/bench.sh`, which builds it in release for `x86_64-linux-gnu`,
`x86_64-linux-musl` and `x86_64-windows-gnu` and prints, for each workload and allocator, the time
and the peak and final memory the process holds. The workloads are the shapes a compiler makes: many
small blocks freed at the end, small blocks freed in a different order than made, blocks that grow
by `Resize`, and a mix of sizes up to the segment limit. `GeneralAllocator` is accepted when, on
each target, the geometric mean of its times is at most 1.2 times that of `Heap.C()` and the memory
it holds after the workloads free everything is no more than that of `Heap.C()`. The results of the
run that accepts it are recorded in the commit that says so.

## Consequences

Not recorded.
