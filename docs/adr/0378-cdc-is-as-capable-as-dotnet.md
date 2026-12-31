# 378. cdc is as capable as dotnet

Date: 2026-12-31

## Status

Accepted

Amends [325. dotnet commands in cdc](0325-dotnet-commands-in-cdc.md)

## Context

325 had `cdc` answer every command of `dotnet`, and wrap it where CΔ adds nothing, so `cdc` carried
commands that only ran `dotnet` under another name.

## Decision

`cdc` is as capable as `dotnet` for a CΔ programmer; it need not answer every command of `dotnet`.
Each `dotnet` command is decided by its use to a CΔ programmer: when they would run the `dotnet`
command together with the `cdc` one, `cdc` wraps it; when the wrap is useless but a capability of its
own is useful, `cdc` has the capability without the wrap; when both, its own part and the wrap.
`dotnet` stays the user's tool for the rest.

`cdc tool`, `cdc msbuild`, `cdc sdk check` and the `dotnet --info` part of `cdc --info` are removed.
The other rows of [compiler/dotnet-parity.md](../compiler/dotnet-parity.md) stay as they are.

## Consequences

The roadmap no longer requires every row of that table not marked missing.
