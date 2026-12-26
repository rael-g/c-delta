# 365. An optional slot no implementation can answer stays null

Date: 2026-12-26

## Status

Accepted

## Context

A table with a slot a CΔ struct cannot answer (a callback, a sequence the caller fills, a text
sequence or a text return) is projected with no `Of`, in CΔ, C# and Zig alike. An `ann.optional`
slot that an implementation leaves out is already null, which C tests before it calls. When the
slot C cannot be answered is optional, the table lost its implementation for a slot C never
requires.

## Decision

- An `ann.optional` slot that a CΔ struct cannot answer does not take the `Of` of its table: the
  method keeps its default body for calling the slots C fills, no implementation declares it, and
  the table an implementation makes holds null in that slot.
- A CΔ struct that implements the interface and declares that method is `CD6026`: through the
  interface C# would call the struct's method, and C would find null.
- The projection names those methods in `LeftNull` of the interface's `[CTable]`, so the check
  reads the contract and not the bridge.
- In C#, `<Name>Base` declares that method neither abstract nor virtual, so no class can override
  it, and its copy of the table holds null in that slot. In Zig, an implementation does not declare
  it, and the table holds null.
- A slot that is not optional and that no implementation can answer still leaves the table with no
  `Of`, as before.

## Consequences

A table whose only unanswerable slots are optional can be implemented in all three languages, and C
sees null where it already handles null.
