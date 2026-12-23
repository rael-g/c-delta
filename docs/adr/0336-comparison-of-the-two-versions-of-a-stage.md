# 336. Comparison of the two versions of a stage

Date: 2026-12-23

## Status

Accepted

## Context

Not recorded.

## Decision

Both versions of a stage are compared on what they write. For each conformance case and golden file,
on the targets the case already runs for, the C# pipeline dumps the IR the stage receives,
`cdelta-stages` runs the CΔ stage over it, and its output must equal the C# stage's byte for byte;
nothing is compiled twice. This is a phase of `eng/ci.sh`, so it runs before every push and on the
hosted runners. A C# component passes alone when its project is deleted, the C# driver reaches the
stage through `cdelta-stages`, and `eng/ci.sh --full` and every hosted run are green. Each of its
xunit tests becomes a `[Test]` method in the CΔ file it tests or a golden file, and the commit that
deletes it says which.

## Consequences

Not recorded.
