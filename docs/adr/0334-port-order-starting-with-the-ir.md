# 334. Port order starting with the IR

Date: 2026-12-23

## Status

Accepted

Amends [117. IR as the host boundary](0117-ir-as-the-host-boundary.md)

Amended by [344. Std modules, registry and libclang of the port](0344-std-modules-registry-and-libclang-of-the-port.md)

Amended by [348. What the comptime port reads](0348-what-the-comptime-port-reads.md)

## Context

The order of M10 put `Backend.C` first, but a backend reads IR and the C# one calls the printer for
its orderings, so it cannot be CΔ before the IR model, printer and parser are.

## Decision

The IR is ported first, and a ported stage runs as a program over IR text. The IR comes first, with
the codes, spans and severities of `Diagnostics` it uses, then `Backend.C`, then the rest in the
order of the roadmap. While the compiler is in two languages the C# driver stays the pipeline, and
D117's library called in process waits for the native `cdc` of D245: each ported stage is reached
through `cdelta-stages`, an internal CΔ program of the tree with one command per stage, which reads
the text IR of D114, already exact on a round trip, and writes what the stage writes. It is never
distributed and goes away when `Cli` is CΔ.

## Consequences

Not recorded.
