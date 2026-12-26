# 366. The layout of the binary IR format

Date: 2026-12-26

## Status

Accepted

## Context

The binary IR format of ir.md fixed the magic, the byte order, the width of counts and strings and
that tables follow in their order, but not the version's width, the order of the module's fields
and side tables, the layout of a record, optional values, or how the two versions of the IR model
are compared on it.

## Decision

- The version is a `u32`, starting at 1.
- A module writes every field of the in-memory `Module` in its declaration order, the tables as a
  count and their records; the dictionaries from key to id and the interning maps are not written,
  since a reader rebuilds them. `ErrorNames` is a count of name and `i32` code pairs, in ordinal
  order of the name.
- A record writes its fields in declaration order: ids, `int` and enums in 4 bytes, `bool` in 1,
  `Int128` in 16, a range as its start then its count.
- An optional value is a byte, 0 when absent or 1, then the value when present, so absent and an id
  of `None` stay distinct.
- A body writes its tables in declaration order (`Locals`, `Blocks`, `Statements`, `Places`,
  `Projections`, `Operands`, `Rvalues`, `Args`, `SwitchCases`); a block is its list of statement ids
  then its optional terminator; a module's bodies are a count of optional bodies.
- The declaration order of the C# model and of its CΔ port is the same, and is the layout: a change
  of either changes the version.
- `cdelta-stages write-ir <text> <binary>` and `read-ir <binary>` convert, so the CΔ version is
  compared on the bytes the C# writer gives. The conformance suite writes `<dump>.cdir` beside each
  stage dump it keeps, and the unit tests of the IR round-trip the golden files.

## Consequences

The format is fixed by the model, so the writer and reader are mechanical and the two versions are
compared byte for byte; reordering a field is a format change.
