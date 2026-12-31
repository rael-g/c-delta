# 386. Pointers out of the public std

Date: 2026-12-31

## Status

Accepted

Amends [26. No allocation by the language](0026-no-allocation-by-the-language.md)

Amends [352. Pointers of returns, outputs and sequences of tables](0352-pointers-of-returns-outputs-and-sequences-of-tables.md)

Amends [362. A borrowed struct handed out through an output](0362-a-borrowed-struct-handed-out-through-an-output.md)

## Context

A raw pointer is unsafe code at every use, and the std is the first code a program reads. Six public
members of the std took or gave one where a safe form exists: a handle reaches an object that
lasts, a span a block, a reference one value, and a `string` or a span of bytes a text. The
projection gave one too, for an output that hands out memory C holds.

## Decision

| Member | Becomes |
|---|---|
| `Mem.Create<T>`, `Mem.TryCreate<T>`, `Mem.Destroy<T>` | removed; an object that lasts is a `Handle<T>` of a `Pool<T>`, and a block is `Mem.AllocSpan<T>(allocator, n)` |
| `CString.Pointer` | private; the public side is `AsSpan()`, and the projection takes a `CString` where C wants a `char` pointer |
| `Directory.Enumerator.Open(byte*)` | `Open(string)` |
| `CInterop.Flexible<S, E>(S*, int)` | `Flexible<S, E>(ref S, int)` |

Inside the std and the corelib:

- `stackalloc` with a pointer becomes a `Span<T>`, from `new T[n]` (D307) or a collection
  expression;
- a `T*` parameter used once becomes `ref`;
- a text passed as `byte*` becomes a `string` or a `ReadOnlySpan<byte>`;
- `Startup.ArgValues()` of the corelib is not public, and `Process.Args()` is the way to the
  arguments.

The internals of the allocators (`GeneralAllocator`, `Heap`, `DebugPages`, `ThreadHeaps`) and the raw
layer of C interop keep their pointers, since addresses are what they handle.

In the projection, an output that hands out memory C holds is a span over it instead of `out T*`:
`ann.typed` on an `ann.out` `void` pointer to pointer is `out Span<T>` of one element, or
`out Span<byte>` of one byte on a slot, and `ann.out` with `ann.borrowed` on a pointer to a pointer to a
struct is `out Span<T>`, or `out ReadOnlySpan<T>` for a `const` pointee, of one element, or empty
when C wrote null with `ann.optional`.

## Consequences

No public member of the std, and no projected signature, takes or gives a raw pointer outside the
`Handle` of an owner and the raw layer. Code that called `Create<T>` takes a `Pool<T>` or a span, and
code that read an output pointer reads the first element of its span.
