# 363. What a callback hands back and a table it is generic over

Date: 2026-12-26

## Status

Accepted

Amends [353. What C hands to a callback or an implemented slot](0353-what-c-hands-to-a-callback-or-an-implemented-slot.md)

## Context

A parameter of a callback takes the form a parameter of a function takes, seen from the side that
receives it (D353). Three forms do not follow from that alone. With `ann.typed(table)`, a function
is generic over the interface it hands C, but a delegate is one type, fixed when the callback is
declared. With `ann.out` and `ann.owned`, the callback hands C a value C ends. With `ann.out` and
`ann.text`, the callback hands C a text C reads after the callback returned.

## Decision

- A callback parameter with `ann.typed(table)` is `Interface<T>`, the delegate generic over `T`,
  and the function the callback is passed to takes a type parameter of its own for it, after its
  others, with the same constraint as an `ann.typed(table)` parameter of a function. A callback in a
  field of a struct, which no call makes generic, keeps it refused as `ann.typed`, and so does a
  callback of a slot, a callback kept past the call (`owner`, `kept`, `once`), and a function that
  would need more than one type parameter for them. In Zig the function takes `comptime T: type`
  and the type of the callback names that `T`.
- A callback parameter with `ann.out` and `ann.owned` is `out` the owner: the delegate gives C the
  value, the trampoline writes its handle, and the value is C's to end; the delegate does not end
  it. When the callback fails, or C passed null for an output with `ann.optional`, the trampoline
  ends the owner the delegate assigned, before it writes the zero value (D361). The trampoline of
  an implemented slot ends an owner its implementation assigned in the same two cases.
- A callback parameter with `ann.sequence(count)` of a table is refused in Zig as `ann.sequence`,
  as a slot that receives such a sequence has no `implement`: making the values from C's pointers
  would allocate.
- A callback parameter with `ann.out` and `ann.text` stays refused as `ann.text`, as a slot that
  returns a text is one a CΔ struct cannot answer: the callee has no memory C may hold after the
  callback returns. A callback that hands back text takes a buffer, a sequence C passes.

## Consequences

The forms of the Parameters table hold for a callback, except a text handed back, which has none
in any language.
