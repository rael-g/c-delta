# 267. Annotation vocabulary

Date: 2026-12-06

## Status

Accepted

Amends [183. Doc comments as text](0183-doc-comments-as-text.md)

Amends [170. Language-neutral annotations](0170-language-neutral-annotations.md)

Amended by [351. A callback context that ends at its last callback](0351-a-callback-context-that-ends-at-its-last-callback.md)

Amended by [352. Pointers of returns, outputs and sequences of tables](0352-pointers-of-returns-outputs-and-sequences-of-tables.md)

Amended by [353. What C hands to a callback or an implemented slot](0353-what-c-hands-to-a-callback-or-an-implemented-slot.md)

Amended by [354. Owners of several tables and borrowed handles](0354-owners-of-several-tables-and-borrowed-handles.md)

Amended by [358. Pointers in fields and borrowed values of owned types](0358-pointers-in-fields-and-borrowed-values-of-owned-types.md)

Amended by [359. A C# callback a slot keeps](0359-a-c-callback-a-slot-keeps.md)

Amended by [360. A sequence over a fixed array](0360-a-sequence-over-a-fixed-array.md)

Amended by [361. A failed callback zeroes its outputs](0361-a-failed-callback-zeroes-its-outputs.md)

## Context

Projections of zlib, sqlite, Vulkan and KernelEngine written by hand in CΔ, without kabic's output,
differed from the raw import in 83 places; each was asked which fact the header did not say and how
C# would show it.

## Decision

The annotation vocabulary is the facts the clean room found. They reduce to the directions of a
pointer, optional and required pointers, sequences with their count, the two-call enumeration, text,
flags, chains of extending structs, owners and what ends them, borrowed pointers and how long they
live, pinned structs, status conventions, closures of a callback and its context, callbacks that ask
to stop, and tables of function pointers over a `self`. A fact a header already states, through
`const` or an attribute, is read from it; facts written only in a specification, such as packed
versions or threading rules, are left out. Doc tags take the `@param[out]` and `@param[in,out]` many
headers already write, and `@ann` for the rest, which closes D183. Read against kabic's tags
afterwards, the vocabulary gained the facts kabic had found and the clean room had missed or left
out: an integer holding an enum member, a boolean or an identifier, a default value, a callback
called once after its function returns, and a pointer the callee keeps until a release with a key.

## Consequences

Not recorded.
