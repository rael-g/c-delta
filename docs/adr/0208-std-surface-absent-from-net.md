# 208. Std surface absent from .NET

Date: 2026-12-04

## Status

Accepted

Amended by [309. Console writes without errors](0309-console-writes-without-errors.md)

Amended by [382. Debug.Assert as in .NET](0382-debug-assert-as-in-net.md)

## Context

One set per module, mapped from `errno` and Win32 by a table, lets a caller match errors without
reading every member, and since errors are identified by name, `NotFound` is one error from every
module.

## Decision

The std surface .NET lacks is written in std.md, with one error set per module, `Console` for
standard output, `Debug.Assert` as illegal behavior and `<math.h>` in the corelib. Standard output
returns its errors, because a closed pipe is a real failure, while `Debug.Print` drops them, since
it reports other failures. An assertion states a fact the code relies on, so a false one is illegal
behavior: checked where safety is on and assumed where it is off, which is what the modes are for.
.NET's `Math` and `MathF` are corelib names already, so `<math.h>` is reached through them, and the
std adds only overflow as a value, since `unchecked` already wraps and `checked` already panics. A
type that keeps an allocator frees what it holds in `Dispose`, the .NET name for giving resources
back.

## Consequences

Not recorded.
