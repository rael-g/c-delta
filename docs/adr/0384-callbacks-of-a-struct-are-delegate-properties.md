# 384. Callbacks of a struct are delegate properties

Date: 2026-12-31

## Status

Accepted

Amends [301. Slots that share a context field](0301-slots-that-share-a-context-field.md)

Amends [372. A context reaches the callbacks of the items of a list](0372-a-context-reaches-the-callbacks-of-the-items-of-a-list.md)

## Context

The function pointer fields that share a context field were an interface, set at once from an
interface value whose object the caller kept alive (D301), and the items of a list that receive the
same context were a generic struct over the caller's type (D372). A callback of a function is a
delegate with the C ABI, whose delegates live in a cell C gets the address of (D371), so a field had
a form of its own that a function no longer has.

## Decision

- Each function pointer field that a `void` pointer field with `ann.context` names is a property of
  the `[CCallback]` delegate of its callback, named after the field, nullable with `ann.optional`.
  `I<Struct>` and `With<Context>` are gone.
- The context field is private and points to the struct's cell, which holds the delegate of each
  such field. The struct has a constructor that takes `IAllocator allocator` and allocates the
  cell, and `Dispose`, which frees it. Setting a property writes the delegate into the cell and the
  field's trampoline into the field; setting one on a struct without a cell, as `default`, panics
  with `no callback cell`. Reading one gives the delegate of the cell, or, on a struct C filled, the
  function pointer and the context C holds.
- The cell must outlive the scope of the `ann.context`, as any memory C keeps. Where that scope is
  past the call, a lambda assigned to a property captures nothing or one `Handle<T>` (D371).
- The callback field of the element of a sequence field that receives the struct's context is a
  property of its delegate too. The cell holds the struct's delegates and not one per item, so a
  delegate assigned to it captures nothing, and C calls its function with the struct's context.
  `<Element><T>` and `With<Context><T>` are gone.
- In C#, the fields are properties of the delegate type, and the context field holds a `GCHandle`
  of the struct's delegates, made by the first setter and freed by `Dispose`; the function field of
  an element stays `delegate* unmanaged[Cdecl]` taking the context as `nint`. Zig keeps
  `with<Context>` and `<Element>Of(T)`.

## Consequences

A descriptor's callbacks are written as lambdas that capture a handle, assigned one by one, and the
descriptor ends its cell as any value that allocates. Items of a list reach their state through
what C passes them, not through a type of the caller's.
