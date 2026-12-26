# 367. The messages of the body provider and their record

Date: 2026-12-26

## Status

Accepted

## Context

ADR 348 has the C# pipeline record the requests its core makes to the body provider and the
answers, as messages of the binary IR format, so the CΔ instantiation is compared on a replay.
A probe over the conformance suite showed what the documents left open: a request appends to the
module (functions, types, constants, strings) beyond the body it answers, the module only grows,
the core repeats a few requests, lowering reports diagnostics, and instantiation reads build facts
no request carries.

## Decision

- A request is the header (`CDIR` and the version), a `u32` kind and its declaration id. The kinds
  of the body provider are, from 1: `Lower`, `Methods` of a struct, `Methods` of an interface,
  `Interfaces`, `GenericMethods` of a struct, `Constructors`, `GenericMethods` of an interface,
  `HasErrors`, and `References` of a struct, an enum, a union, an interface and a function (9 to
  13). The operations of a session take the kinds after them.
- A response is the header, the same kind, the additions to the module, the result, and the
  diagnostics. The additions are every table of `Module` in declaration order, each a count and
  only the records the request appended; `Name`, `Stage` and `Target` are not among them. `Lower`
  answers an optional `Body`; a list is a count and its ids; `HasErrors` a `bool`; a `Reference`
  its fields in declaration order.
- A diagnostic is its code as a string, a severity byte (0 error, 1 warning), its path, line and
  column, its construct, its notes (each an optional location and a text), and its rendered message,
  so a code of the registry rebuilds the diagnostic and a foreign one still has its text.
- The record is `ir/provider.cdrec` beside the stage dumps, written only when every stage is dumped
  and with the comptime cache off, for the main pipeline run. It is a sequence of entries, each
  preceded by its `u32` length: the build facts (mode, target, `LinkLibC`, test, build options,
  package and dependency roots), the lowered module before the core ran as a binary message, then
  each request and its response in the order made, repeats included.
- A replay answers the core strictly in that order and fails on any other request, so a stage that
  asks differently is caught. `cdelta-stages rewrite-record` reads and writes a record, and the
  comparison requires the C# bytes; the conformance suite replays each record and requires the same
  `Instantiated` text and diagnostics.

## Consequences

The record is the protocol `cdelta-roslyn` will answer live, so the native `cdc` meets no new
encoding, and the CΔ instantiation can be compared on real builds before the frontend is native.
