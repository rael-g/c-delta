# 265. Decoded form of the comptime interpreter

Date: 2026-12-05

## Status

Accepted

## Context

Measured on the Unicode tables, it spent most of its time walking the IR and asking the module for
types and layouts at every statement, and allocating managed objects for values.

## Decision

The comptime interpreter executes a decoded form over frames of bytes. Each function is decoded once
per build into a linear form with operations specialized by type and operands resolved to offsets;
frames are bytes with scalar locals split into slots, so the record of written bytes is kept only
where pointers reach. An embedded file is one `bytes` constant and a memoized argument names a
global instead of printing it. Compiling comptime code to native code is not done: it would be a
second execution of the semantics to keep equal, for a gain the decoded form may already give.

## Consequences

Decoding the scalar statements and embedding files as one constant brought the Unicode tables from
5.2 s to about 2.2 s, under the budget of M7, so the rest of the form belongs to the build speed
arc, where a comptime stress program measures it.
