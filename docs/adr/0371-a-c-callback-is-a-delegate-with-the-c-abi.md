# 371. A C callback is a delegate with the C ABI

Date: 2026-12-30

## Status

Accepted

Amends [347. Tables chosen at run time and contexts kept past the call](0347-tables-chosen-at-run-time-and-contexts-kept-past-the-call.md)

Amends [351. A callback context that ends at its last callback](0351-a-callback-context-that-ends-at-its-last-callback.md)

Amends [302. Text parameters of callbacks](0302-text-parameters-of-callbacks.md)

Amends [359. A C# callback a slot keeps](0359-a-c-callback-a-slot-keeps.md)

## Context

A table with a slot that takes a callback was projected for calling only (D365): the implementation
would receive a delegate or an interface value, and C passes a function pointer and a context. A
callback kept past the call was an interface value (D347, D351), used for what is not a table, whose
object the caller kept alive by hand. A CΔ delegate is already a function and a context, but its
function had the CΔ signature, and the context of a capturing lambda is its frame, which dies with
the call. C keeps one `void` pointer for all the callbacks of a call, which several delegates do not
fit.

## Decision

- The delegate of a C callback has the C ABI and is marked `[CCallback]`; the projection generates
  it. A lambda or a method converted to it compiles to a C function of the callback's raw
  signature, which converts the parameters and runs the body. A delegate C gives is C's function
  and context, and invoking it calls the one with the other, converting the arguments as a call
  into C does.
- A text parameter of a callback is `CString`. `CString` converts implicitly to `string`, a view of
  its bytes up to the NUL, with no copy, so a callback reads its text as a `string`.
- A callback is a delegate in every scope; no callback is an interface value. Where C keeps it past
  the call (`owner`, `kept`, `once`), a lambda passed to it captures nothing or one `Handle<T>`,
  whose words its context holds (D380); any other capture is `CD2002`, since its frame dies with
  the call. The projection marks such a parameter `[Stored]`, which any function may put on a
  delegate parameter it keeps past the call, and the compiler checks the lambdas passed to it.
- The projection puts the delegates of one call in one cell, passes C the cell's address as the
  context, and passes as each callback a trampoline that reads its delegate from the cell and
  invokes it. Callbacks that share a context share the cell, with no form of their own.
- With `scope: call` the cell is on the caller's frame. A cell C keeps past the call comes from
  `IAllocator allocator`, the first parameter of the projected function, as every member of the std
  that allocates takes one, and a cell the allocator cannot give panics. It is freed when its scope
  ends: for `once`, by the trampoline of `last` after its delegate returns; for `owner`, by the
  `Dispose` of the projected owner, which holds it; for `kept`, by the `Dispose` of the owner that
  `key` names. An owner that receives several such calls chains their cells and frees them all. It
  is also freed when the call fails. A callback C keeps with no end the projection
  sees, as `kept` whose `key` is not an owner, is refused as `ann.context`.
- A slot that takes a callback is implemented: the implementation takes the delegate C passes,
  keeps it as long as the scope lets C use it, and calls it. A slot with a callback no longer takes
  the `Of` away. Calling such a slot through a value C filled passes the cell on the frame with
  `scope: call`; with a scope past the call a caller calls it through an extension method of the table's
  interface value, of the same name, that takes `IAllocator allocator` first for the cell and returns the delegate over the cell,
  whose `Dispose` frees it once C no longer uses it (D393), while the interface method an
  implementation declares and C calls takes the delegate only; calling that method there is
  `CD2017`.
- In C#, the delegate is a C# delegate, and a function keeps it in a `GCHandle` as before. The
  method of `<Name>Base` takes the delegate, which the trampoline makes over the pair C passes; the
  method of `<Name>Table` takes the delegate and keeps its `GCHandle` as the scope says. In Zig, the slot takes `<Callback>`, a `struct { context, function }`
  with `invoke`, for both sides.

## Consequences

Devices and substitutes of tables with callbacks are written over the projection, keeping the
delegate C passes. Code that passed an interface value for a callback passes a lambda that captures
a handle, and a function that keeps a callback takes the allocator of its cell. A callback's text is
read as `CString` or through its conversion to `string`.
