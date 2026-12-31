# 375. An export implements an annotated declaration with its projected signature

Date: 2026-12-30

## Status

Accepted

## Context

A package that implements the functions its own header declares, as a plugin's factory, its parts
and its log setter, writes each export with the raw signature (`CD6023`) in C types (`CD6004`), and
lowers spans, `Result`, optionals, owners and interface values by hand, though the header carries
the annotations. A slot of a table is already projected both ways: its trampoline turns what C
passes into the projected values, calls the implementation, and turns the result back.

## Decision

- An export whose C name is a function an import of the package declares may be written with the
  signature the projection gives callers of that declaration, instead of the raw one. The compiler
  then generates the C function of that name with the raw signature, which converts as the
  trampoline of an implemented slot does (Tables, D353, D363) and calls the export, which keeps no
  symbol of its own.
- A declaration a CΔ struct could not answer as a slot (a text return, a sequence the caller fills,
  a text sequence) keeps only the raw signature; a projected signature for it is `CD6023`, with the
  reason in the note.
- A signature that is neither the raw nor the projected one is `CD6023`, with both in the note.
- The projected signature is a slot's: a callback is the delegate of D371, the function pointer and
  the context C passes, which the export keeps as long as the scope lets C use it, nullable with
  `scope: replaced`; it takes no allocator, since C keeps the context it passes. `scope: copied`,
  `<Struct>Refs` and `ann.typed(table)` keep the raw signature. A release function takes the owner
  by value, and `ann.typed` is over `byte`.
- The generated functions are in a file of their own beside the projection,
  `<Namespace>.exports.csz`.
- Only CΔ exports this way; the C# and Zig projections stay for callers.

## Consequences

The factories, parts and log setters of a plugin are written over the projection, and `CD6004`
applies only to exports that implement no imported declaration.
