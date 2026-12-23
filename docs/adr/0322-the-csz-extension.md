# 322. The csz extension

Date: 2026-12-17

## Status

Accepted

Amends [311. The cdl extension and the language server](0311-the-cdl-extension-and-the-language-server.md)

## Context

D311 named CΔ sources `.cdl`, an extension already taken by the text form of netCDF and by languages
that describe circuits, so an editor or a file manager may claim it. `.csz` keeps `cs`, which says
the syntax is that of C#, is not matched by the `*.cs` patterns of the .NET tools, and names no
known format.

## Decision

A CΔ source is a `.csz` file. Everything D311 says of `.cdl` holds for `.csz`.

## Consequences

Not recorded.
