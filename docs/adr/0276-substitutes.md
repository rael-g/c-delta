# 276. Substitutes

Date: 2026-12-06

## Status

Accepted

Amends [187. Scope of M6 to M10](0187-scope-of-m6-to-m10.md)

Amends [189. Tests and assertions](0189-tests-and-assertions.md)

## Context

Code that tests against interfaces and C tables needs stand-ins that answer and record, and C# gives
no way for one generic struct to implement any interface, so the test declares `[Substitute<T>]
partial struct` and a hook of `CDelta.Testing.Substitutes` writes its other part from `TypeInfo`, in
test builds only.

## Decision

Substitutes are a package written by a compilation hook, and come before M10. Its storage has fixed
sizes the attribute sets, so it allocates nothing, and a slot is configured and checked through
`When` and `Received` members named after it rather than by calling it in a recording mode, which
would hide control flow behind ambient state. It moves from the arc Testing to M9 because the parts
of KernelEngine written in CΔ are tested against substitutes, and they should not wait for the end
of M11.

## Consequences

Not recorded.
