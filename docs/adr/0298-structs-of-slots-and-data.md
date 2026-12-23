# 298. Structs of slots and data

Date: 2026-12-10

## Status

Accepted

## Context

A table is a contract of behavior only, so a struct whose function pointers sit beside data, as the
stream structs of multimedia libraries and the context objects handed to callbacks, is not an
interface: it is a struct, and its fields are what C code reads and writes. Refusing it left every
callback that receives one raw.

## Decision

A struct of slots and data is a struct, with a method per slot. So it projects as the struct it is,
its data fields by the rules of any struct, each function pointer field kept as a field of its
function pointer type, which C code fills and a CΔ function may fill too; and each function pointer
field with a parameter that is a pointer to the struct itself also gives an extension method on
`ref` of the struct, named as a function would be, which passes the struct's address for that
parameter and projects the rest as a function's. A callback that receives a pointer to such a
struct, or to any plain struct, receives it as `ref T`, or `in T` when `const`, valid during the
call, since the struct is the callee's to read and C hands one element. `ann.table` stays a struct
of function pointers only.

## Consequences

Not recorded.
