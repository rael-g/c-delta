# 246. Generic numeric Parse

Date: 2026-12-04

## Status

Accepted

## Context

C# lowers each static extension member to a method of its class, so one `Parse(string)` per receiver
collides by return type; a class per receiver would add a public name per type that no caller
writes.

## Decision

The numeric `Parse` is one generic static extension over `INumber<T>`. One generic extension keeps
`int.Parse(s)` and dispatches on `TypeInfo` at comptime.

## Consequences

Not recorded.
