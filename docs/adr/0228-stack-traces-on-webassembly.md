# 228. Stack traces on WebAssembly

Date: 2026-12-04

## Status

Accepted

## Context

The call stack of wasm is outside linear memory, so no frame chain exists to walk, and a shadow
stack would cost every call of every build that keeps stack traces, Debug included. Refusing
`StackTraces` there would fail every Debug build for wasm.

## Decision

WebAssembly builds capture no stack trace and keep their function names.

## Consequences

The runtime already prints a trace when the panic traps, and it only needs the module's names.
