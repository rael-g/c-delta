# 217. Interface queries in comptime

Date: 2026-12-04

## Status

Accepted

## Context

C# checks a generic body once, so neither the hole of an unconstrained `AppendFormatted<T>` nor a
field known only as a `TypeInfo` can call `IFormattable`, and matching methods by name would make
formatting structural where the interface makes it declared.

## Decision

Comptime code finds the interfaces of a type through `TypeInfo.Implements` and `Implementation`. The
std already walks values by `TypeInfo`, so the query belongs beside `Fields` and `Methods` and gives
the methods as delegates through `As<TDelegate>()`; equality stays with the core (D206) because
there the .NET name already exists and needs nothing new, while formatting is std code that needs a
general answer, which any program walking types can use too.

## Consequences

Not recorded.
