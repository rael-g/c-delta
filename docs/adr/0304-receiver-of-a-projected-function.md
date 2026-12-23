# 304. Receiver of a projected function

Date: 2026-12-16

## Status

Accepted

## Context

A C library does not always put its object first: stdio takes the stream last in `fputs`, `fread`
and `fwrite`. Taking only the first parameter as the receiver left those functions free, and a
projection of stdio half methods.

## Decision

The receiver is the first parameter that points to an owner. The receiver is the first parameter
that points to an owner, wherever it stands; the options still make a function `free`.

## Consequences

Not recorded.
