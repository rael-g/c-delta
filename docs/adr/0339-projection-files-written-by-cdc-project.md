# 339. Projection files written by cdc project

Date: 2026-12-23

## Status

Accepted

Amended by [342. Edges of the C# and Zig projections](0342-edges-of-the-c-and-zig-projections.md)

## Context

kabic grouped its imports in a manifest of domains, and the plan kept one, with a `--lang cdelta`
beside the others; but the project already says which imports are projected, and the CΔ projection
exists only in the build (D268).

## Decision

The C# and Zig projections are files that `cdc project` writes from the project. So `cdc project
--lang csharp` or `zig` projects every import with `Project` into `--out`, for `--target`, from the
same annotations and options, with a `<Namespace>.<lang>.projection` for what one language alone
chooses. It writes the projection, its raw layer written from the IR, a shim of what only C reaches,
a refusal file and an index that removes stale files, and nothing to build them; `--check` writes
nothing and fails on any difference. Each form of
[compiler/projection.md](../compiler/projection.md) has a C# and a Zig column: a status throws in C#
and is an error set in Zig, an owner is the same struct with `Dispose` or `deinit`, and helpers are
generated in each output, so no runtime package exists. The probe, zlib, sqlite and Vulkan suites
run in both languages over the CΔ suite's files
([compiler/testing.md](../compiler/testing.md#projection-suites)).

## Consequences

Not recorded.
