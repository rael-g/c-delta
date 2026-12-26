# 353. What C hands to a callback or an implemented slot

Date: 2026-12-25

## Status

Accepted

Amends [267. Annotation vocabulary](0267-annotation-vocabulary.md)

Amended by [363. What a callback hands back and a table it is generic over](0363-what-a-callback-hands-back-and-a-table-it-is-generic-over.md)

## Context

A callback receives what C passes to it, and so does a slot of a table that CΔ, C# or Zig
implements. A callback's parameter was projected only when it was a struct pointer or a text, so a
callback that receives a sequence, an output, a table value or memory of a type the caller chose
was refused, and with it every function or slot that takes it. A slot's return with `ann.typed`
stopped the compiler, since a C table cannot dispatch a generic method. And what an implemented
slot does with its output when it fails, or when C passes it a null pointer, was not said.

## Decision

- A parameter of a callback takes the form a parameter of a function takes, seen from the side
  that receives it: `ann.sequence(count)` is a span over what C holds, its `count` leaving the
  signature; `ann.out` is an output the trampoline writes back; a pointer to a table is that
  table's interface value; `ann.typed` is over `byte`, as on a slot. Every view is valid during the
  call.
- A slot's return with `ann.typed` is over `byte`, as its parameters and outputs are.
- When the implementation of a slot fails, the trampoline writes the zero value to each `ann.out`
  pointer C passed, as a call into C assigns `default` to its outputs when it fails.
- A slot's receiver with `ann.optional` may be null: the trampoline then returns what it returns
  for an exception, without calling the implementation, and writes the zero value to the outputs.
  An `ann.out` parameter with `ann.optional` may be null, and the trampoline then does not write
  it. Without `ann.optional`, a null pointer is a broken contract that the projection does not
  check, as C does not.

## Consequences

Callbacks that hand over buffers, results and other tables are projected in every language, and
a table whose slots take them can be implemented. The implementation of a slot cannot leave an
output unwritten on failure. The caller that passes null where the header allows it says so with
`ann.optional`, and a null the header does not allow reaches the implementation as it would reach
C.
