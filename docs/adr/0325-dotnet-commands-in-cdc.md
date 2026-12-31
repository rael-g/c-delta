# 325. dotnet commands in cdc

Date: 2026-12-18

## Status

Accepted

Amended by [378. cdc is as capable as dotnet](0378-cdc-is-as-capable-as-dotnet.md)

## Context

A C# developer came to `cdc` knowing `dotnet`, and found some commands with another name, some
missing, and no list saying which.

## Decision

`cdc` answers every command of `dotnet`, and wraps it where CΔ adds nothing. `cdc` already carries a
self-contained .NET, so a command with nothing of CΔ in it, such as `new editorconfig`, `sln` or
`nuget push`, runs `dotnet` with the same arguments rather than being written again; a command whose
work differs in CΔ is `cdc`'s own, and a command for something CΔ does not have is refused with the
reason. [compiler/dotnet-parity.md](../compiler/dotnet-parity.md) is the table, and a test keeps
every row true.

## Consequences

Not recorded.
