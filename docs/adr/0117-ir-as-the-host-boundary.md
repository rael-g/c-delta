# 117. IR as the host boundary

Date: 2026-11-25

## Status

Superseded by [245. Native cdc and compilation hooks](0245-native-cdc-and-compilation-hooks.md)

Amended by [334. Port order starting with the IR](0334-port-order-starting-with-the-ir.md)

## Context

Not recorded.

## Decision

The IR is the boundary between the host and the native compiler. The host lowers to IR and passes it
to the native core, a CΔ library with an `[Export]` C API that the host calls through `[DllImport]`.
The IR gains a binary format for that call. The text format of D114 stays the format of tests and
dumps.

## Consequences

Not recorded.
