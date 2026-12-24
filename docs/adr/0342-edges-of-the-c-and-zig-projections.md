# 342. Edges of the C# and Zig projections

Date: 2026-12-24

## Status

Accepted

Amends [339. Projection files written by cdc project](0339-projection-files-written-by-cdc-project.md)

## Context

Writing the C# and Zig projections met edges ADR 339 did not decide: the assembly attribute of
two raw layers, the comparison of layouts when the headers of a target are not installed, the
value a C# table trampoline returns to a status slot after an exception, the order of a Zig
callback and its context, a Zig field and method of one name, and the attribute that marks a
static C declaration.

## Decision

Only the raw layer of the first namespace in ordinal order declares
`[assembly: DisableRuntimeMarshalling]`. The headers of an import are found once, for `--target`,
and read for every compared target with that target's C library. A trampoline that caught an
exception returns, for a status return, the first error member of its status type, `-1` for
`nonnegative` and `1` for `zero` when the type has no members. A Zig callback takes its context
first, in the place of whichever of the two parameters C puts first. A Zig field named as a method
of its struct is written `<name>_raw`, or `<name>_slot` for a function pointer. A `static` C
function or constant global carries `c.static` in the IR and is reached through the shim.

## Consequences

The files a projection writes no longer depend on the headers the machine has installed, and an
exception in a C# table no longer reads as success in C. The suites that copied system headers
for the comparison no longer need to.
