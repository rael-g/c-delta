# 187. Scope of M6 to M10

Date: 2026-11-27

## Status

Accepted

Amends [123. Single-threaded compiler](0123-single-threaded-compiler.md)

Amends [160. Hot reload and the DOM](0160-hot-reload-and-the-dom.md)

Amended by [193. Review in M11](0193-review-in-m11.md)

Amended by [318. Performance arc](0318-performance-arc.md)

Amended by [338. Projections arc beside M10](0338-projections-arc-beside-m10.md)

Amended by [276. Substitutes](0276-substitutes.md)

Amended by [279. Reflection for substitutes](0279-reflection-for-substitutes.md)

Amended by [283. Testing.TempDir in the first version](0283-testing-tempdir-in-the-first-version.md)

Amended by [313. Engine adoption before self-hosting](0313-engine-adoption-before-self-hosting.md)

## Context

Not recorded.

## Decision

M6 to M10 hold what the language and its self-hosting need, and the rest goes to the arcs of M11.
The first version of the std is what the samples and the compiler of M10 need, and the rest follows
with parity with the BCL. Dependencies keep source references with recipes, system libraries through
`pkg-config` and the linkages `Static` and `System`; config headers, `Dynamic`, dependency
providers, C projects and file-based programs are arcs. Build speed is an arc of its own, measured
on a corpus of stress programs before it is optimized, and the compiler stays single-threaded until
it, in place of the M9 of D123. M8 is the CΔ projection with the annotations of the clean room; the
C# and Zig projections, plugins, KernelEngine and hot reload are arcs, in place of the M8 of D160.
M9 keeps GCC and the differential test of toolchains, while MSVC, tier 2 and the rest of C parity
are arcs. A portable project an arc adds is written in CΔ from the start.

## Consequences

Not recorded.
