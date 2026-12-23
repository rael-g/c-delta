# 309. Console writes without errors

Date: 2026-12-16

## Status

Accepted

Amends [208. Std surface absent from .NET](0208-std-surface-absent-from-net.md)

## Context

Most `Try()` of a CΔ program were on `Console.WriteLine`, whose failures are a closed pipe or a full
disk under redirection.

## Decision

Writing to the console does not return an error. `Console` writes return nothing: a closed pipe ends
the program quietly, as C's default `SIGPIPE` does, and any other failure panics, as printing does
in Rust. A program that must handle the error writes through the `File` of `OpenStandardOutput()`.

## Consequences

Not recorded.
