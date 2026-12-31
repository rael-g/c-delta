# 392. Operators, conversions, indexers and Deconstruct as in C#

Date: 2026-12-31

## Status

Accepted

Amends [4. No invisible calls to user code](0004-no-invisible-calls-to-user-code.md)

Amends [143. Operators and explicit conversions on user types](0143-operators-and-explicit-conversions-on-user-types.md)

Supersedes [150. Getter-only user indexers](0150-getter-only-user-indexers.md)

Amends [379. Properties as in C#](0379-properties-as-in-c.md)

## Context

D143 kept a small set of operators to start with, and D004 removed implicit conversions, indexer
setters and `Deconstruct` because syntax would call user code. Properties are kept since D379, so
the same reason no longer cuts these, and a C# programmer writes all of them daily.

## Decision

Implicit conversions, the operators `true`, `false`, `++` and `--`, compound assignment operators,
indexer setters and `Deconstruct` methods are kept as in C#. A setter of the std that grows a
collection uses the allocator the collection keeps and carries `[AllocationPanic]`, as `Add` does.

## Consequences

`CD1005`, `CD1007` and `CD1024` are retired. The std's `Dictionary` indexer inserts, as in .NET.
