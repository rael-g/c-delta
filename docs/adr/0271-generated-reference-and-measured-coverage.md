# 271. Generated reference and measured coverage

Date: 2026-12-06

## Status

Accepted

Amended by [285. Coverage floor](0285-coverage-floor.md)

## Context

Coverage is a report, since a threshold rewards tests that reach code over tests that check it.

## Decision

The reference is generated from doc comments, and coverage is measured, not gated. The documents
describe the design; what each declaration of the corelib, the std and the compiler is comes from
its doc comment, rendered by `docir`, which already reads C# and resolves the names comments
mention, so no reference page can drift from the code. Coverage of CΔ code reuses the `#line`
directives of the C backend: a coverage tool that reads the program's line table counts `.cs` lines
with nothing added to the compiler.

## Consequences

Not recorded.
