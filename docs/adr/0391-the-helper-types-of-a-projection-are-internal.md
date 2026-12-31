# 391. The helper types of a projection are internal

Date: 2026-12-31

## Status

Accepted

## Context

A projection generates types that only its own code uses: the bridge of a table, which calls the
slots and converts its values, the entries, slots and static tables an implementation fills, and the
bits of the slots each implementing type answers. They took the accessibility of the class that
carries `[Import]`, so a public import showed them to every user of the package, in completion and
in its public surface, though no user code names them.

## Decision

The helper types of a projection, `<Name>Bridge`, `<Name>Entry`, `<Name>Slots`, `<Name>Tables` and
`TableBits`, are `internal`, in CΔ and in C#. The types a user names keep the accessibility of the
class that carries `[Import]`.

## Consequences

The public surface of a package lists only the projected types, and the helpers may change between
versions without breaking a user.
