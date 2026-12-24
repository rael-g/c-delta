# 348. What the comptime port reads

Date: 2026-12-24

## Status

Accepted

Amends [334. Port order starting with the IR](0334-port-order-starting-with-the-ir.md)

## Context

The instantiation and the comptime interpreter ask the frontend for bodies, interfaces, generic
methods, constructors and references while they run, so the text IR a stage reads (D334) does not
hold what the CΔ port of them needs to be compared with C#. The caches of comptime results and of
hooks key on SHA-256, which the port order of M10 placed with the std modules of `Toolchain`,
after the interpreter.

## Decision

The C# pipeline records, beside the dump of each conformance build, the requests the core made to
its body provider and the answers, as messages of the binary IR format of
[compiler/frontend-csharp.md](../compiler/frontend-csharp.md) (D345); the CΔ stage of
instantiation answers its provider from that record and is compared on its output as the earlier
stages are. The binary IR format and its messages for the body provider therefore come before the
port of the interpreter, and `cdelta-roslyn` later answers the same messages live. The SHA-2 of
`Std.Crypto` comes before the port of the interpreter.

## Consequences

The record and the live session are one protocol, so the comparison exercises the encoding the
native `cdc` will use, and nothing is written twice. The port of the interpreter waits for the
binary IR format, which moves earlier in M10.
