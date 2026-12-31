# 301. Slots that share a context field

Date: 2026-12-11

## Status

Accepted

Amended by [347. Tables chosen at run time and contexts kept past the call](0347-tables-chosen-at-run-time-and-contexts-kept-past-the-call.md)

Amended by [384. Callbacks of a struct are delegate properties](0384-callbacks-of-a-struct-are-delegate-properties.md)

## Context

A struct may carry function pointers that C calls back with one `void` pointer field the caller set,
as a stream's allocator and its opaque state, or a handle's callbacks and its data. D298 keeps a
function pointer field a field, which leaves the caller writing a C signature over raw types.

## Decision

The slots that share a context field are an interface. `ann.context` on a field may name several
callbacks, and the slots one context field names are `public interface I<Struct>`, a method per slot
as in a table of the `context` form, an `ann.optional` slot with a default body. The struct sets
them with `With<Context>(Interface<I<Struct>> value)`, which writes every slot from the value's
table and the context field from its context, and the slots and the context field are private. The
value must outlive the scope of the `ann.context`, as any value C keeps. A slot that no context
names stays as D298 says.

## Consequences

Not recorded.
