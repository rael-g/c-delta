# Substitutes

`CDelta.Testing.Substitutes` is the official package of test substitutes (D276): a substitute
stands in for an interface or a table of C function pointers, answers every call with `default`
until the test configures it, and records each call so the test can check it. It lives in
`packages/CDelta.Testing.Substitutes/` and is referenced with `Test="true"`
([language/modules-build.md](language/modules-build.md#tests)), so it never reaches a program.

## Declaring a substitute

A test declares the substitute as a `partial struct` with the attribute `Substitute<T>`; a
[compilation hook](language/comptime.md#compilation-hooks) of the package writes the rest of it,
in test builds only (`Builtin.IsTest`). In any other build the hook reports an error at each such
attribute saying that a substitute exists only in test builds, so a declaration outside tests is
named as the cause rather than its uses.

```csharp
[Substitute<IDevice>]
partial struct FakeDevice;

[Substitute<VkDeviceTable>(Capacity = 4)]
partial struct FakeVulkan;
```

`T` is one of:

- an interface that is not `[Union]` and has no static abstract member: the substitute implements
  it, with the interfaces it extends, so code under test receives `Interface<IDevice>.Of(ref fake)`
  or the substitute itself through a constraint;
- a struct with at least one function pointer field, such as a table imported from C: the
  substitute holds a `T` whose function pointer fields point to functions of the substitute, and
  code under test receives `fake.Api()`, a `T*`.

Any other `T`, a generic method of `T`, or a member of `T` whose name is `When`, `Received`, `Api`,
`Context`, `Init` or `Dispose`, is the diagnostic `SUB0001` of the hook, naming the member.

The attribute's named arguments size the substitute, which allocates nothing:

| Argument | Default | Meaning |
|---|---|---|
| `History` | 32 | how many calls of each slot are kept for `Last`, `With` and the call at an index |
| `Rules` | 16 | how many configurations one slot holds |
| `Capacity` | 16 | for a table, how many of its substitutes may be live at once when a slot has no way back to its substitute |

## Slots

Each method of an interface, and each function pointer field of a table, is a slot, named as the
method or field. When an interface overloads a name, the first overload in declaration order keeps
it and the later ones are `<Name>2`, `<Name>3`, and so on.

For each slot the hook writes `<Slot>Call`, a struct with a field per parameter, named as the
parameter, or `Arg<position>` when a C field type gives none; a `ref` or `out` parameter is a field
that a handler may set, written back when the call returns.

A call to a slot records its `<Slot>Call` in the slot's history, which keeps the last `History`
calls and counts all of them, and takes a number from one counter shared by every substitute, for
`InOrder`. It then answers with the newest configuration whose matcher accepts the call, or
`default` for the return and every `out` parameter when none does.

## Configuring

`fake.When.<Slot>` configures a slot:

| Member | Answer |
|---|---|
| `Returns(R value)` | `value` on every call |
| `ReturnsSequence(ReadOnlySpan<R> values)` | the values in order, then the last again; the span must outlive the substitute's use; absent when `R` is a pointer or a function pointer, which no span holds in C#, and `Does` gives such values in turn |
| `Does(<Slot>Handler handler)` | what `handler` returns; `delegate R <Slot>Handler(ref <Slot>Call call)` may set the `ref` and `out` fields |
| `With(<Slot>Matcher matcher)` | the same three members, for the calls `delegate bool <Slot>Matcher(in <Slot>Call call)` accepts |

A slot that returns `void` has `Does` and `With` only. A configuration past `Rules` panics.

## Checking

`fake.Received.<Slot>` checks a slot; a check that fails panics with the slot's name, what was
expected, what was received and the line of the check, as the assertions of `Std.Testing` do:

| Member | Checks or gives |
|---|---|
| `Times(int count)`, `Never()`, `AtLeast(int count)` | the number of calls |
| `With(<Slot>Matcher matcher)` | the same counts over the calls the matcher accepts; it panics when calls were dropped from the history |
| `Count` | the number of calls |
| `Last()` | the `<Slot>Call` of the latest call; it panics when there is none |
| `this[int index]` | the `<Slot>Call` of a kept call, the oldest kept at `0` |
| `SameAs(other)` | the slot was called as many times as another, as a create against its destroy |

`Substitutes.InOrder(params ReadOnlySpan<CallOrder> slots)`, given `fake.Received.<Slot>.Order`
of several slots, checks that each was called and that all calls of each came before the first
call of the next.

## Tables

A slot of a table finds its substitute through its first argument when that argument points to the
table, or when it is the pointer `fake.Context()` that the test hands to code that passes it back;
that is its way back. A table with a slot that has no way back keeps `Capacity` copies of each such
slot's function, one per live substitute: `fake.Init()` takes one and panics when all are taken,
`fake.Dispose()` gives it back, and a call after `Dispose` panics. A table substitute must not move
between `Init` and `Dispose`; a table whose slots all have a way back needs neither, and its
substitutes share their functions.

Fields of a table that are not function pointers keep their default values.

## Example

```csharp
[Substitute<IDevice>]
partial struct FakeDevice;

[Test]
static void RefusesLargeBuffers()
{
    var device = new FakeDevice();
    device.When.CreateBuffer.With(static (in FakeDevice.CreateBufferCall c) => c.Size > 64).Returns(-1);

    var renderer = new Renderer(Interface<IDevice>.Of(ref device));
    renderer.Upload(128);

    device.Received.CreateBuffer.Times(1);
    device.Received.DestroyBuffer.Never();
}
```
