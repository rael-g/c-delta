# Composition

`CDelta.Composition` is the official package of dependency injection (D282): a composition is a
container resolved when compiling, whose [compilation hook](language/comptime.md#compilation-hooks)
writes the code that builds the graph, the code explicit passing would be by hand. Nothing is looked
up at run time, and a missing, ambiguous or circular dependency is a compile error.

## Declaring a composition

```csharp
[Composition]
[Bind<ILog, ConsoleLog>]
[Root<Game>]
ref partial struct Services;
```

A composition is a `ref partial struct` with `Composition`. Its attributes are facts about the
container, never about the types it builds:

| Attribute | Meaning |
|---|---|
| `Bind<TService, TImplementation>` | a parameter of type `TService` is given `TImplementation`, one instance per composition |
| `Transient<T>` | each parameter of type `T` gets its own instance, built where it is asked for |
| `Root<T>` | the composition exposes `T` through a method named after `T`: a `ref` to it, or `Interface<T>` for an interface bound by `Bind` |

The types the composition builds are ordinary types: they take what they need through a
constructor, carry no attribute, and know nothing of the composition, so a type of another package,
C imports included, is built the same way. A type that declares several constructors is built
through the one with the most parameters; two with that many parameters are `COMP0001`. A hook reads
the constructors through `TypeInfo.Constructors` (D328), which does not say which are public, so a
constructor the composition may not call is refused by C# where the generated code calls it.

## What the hook writes

A service is a type that `Root`, `Bind` or `Transient` names; the composition builds no type it is
not told of. For each service that is not transient, a field of a private struct the composition
holds, in dependency order, so the services live as long as the composition does and allocate
nothing of their own; the struct is not a `ref struct`, so a `Factory<T>` can point at it. A
parameter of an interface type is given `Interface<I>.Of(ref field)`, and a `ref` parameter a `ref`
to the field; a `ref` or `in` parameter of an interface type is `COMP0001`. The composition is built
in place, where its local is (D329), so these references stay valid; a copy of it made in the same
method shares the services of the first. A parameter no binding and no service satisfies becomes a
parameter of the composition's constructor, in order of first need, one for each type, so two
constructors that ask for an allocator share the one the caller gives: the composition never invents a
resource its caller must control, such as an allocator. The methods of `Root` return a `ref` to a
field, which the hook marks `[UnscopedRef]`.

```csharp
var services = new Services(allocator);
services.Game().Run();
```

A parameter of type `Factory<T>` is given a factory that builds a new `T`, with its dependencies
resolved as for any other service, each time its `Create()` is called. It builds only `T`, so the
type that receives it still states in its constructor what it creates. `Factory<T>` is a type of the
package: a function the hook writes and an opaque reference to the composition, which the type that
receives it cannot read, so it reaches only what building `T` needs. It is valid while the
composition is, as every service is.

## A composition is a root

A composition exists only as a local variable of the method that creates it. Passing it as an
argument, storing it in a field, static or not, returning it, or capturing it in a closure is the
diagnostic `COMP0002`: a type reaching into the composition would be a service locator, its
dependencies hidden from its constructor. No service is ever given the composition itself. Being a
`ref struct`, a composition cannot be captured, boxed or held by a field outside a `ref struct`,
which Roslyn refuses; the hook reports `COMP0002` for every reference to the composition's type
whose `Role` is `ParameterType`, `FieldType`, `ReturnType` or `TypeArgument` (D328).

## Diagnostics

| Code | Meaning |
|---|---|
| `COMP0001` | a dependency is missing (a service that is not a struct, or an `out` parameter), ambiguous (two public constructors with the most parameters, or two `Bind` of one service) or circular; the message names the constructor that asks for it and the chain that led there |
| `COMP0002` | a composition leaves the local variable of the method that created it |
