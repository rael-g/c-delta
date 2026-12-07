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
partial struct Services;
```

A composition is a `partial struct` with `Composition`. Its attributes are facts about the
container, never about the types it builds:

| Attribute | Meaning |
|---|---|
| `Bind<TService, TImplementation>` | a parameter of type `TService` is given `TImplementation`, one instance per composition |
| `Transient<T>` | each parameter of type `T` gets its own instance, built where it is asked for |
| `Root<T>` | the composition exposes `T` through the method `<T>()`, a `ref` to it |

The types the composition builds are ordinary types: they take what they need through a public
constructor, carry no attribute, and know nothing of the composition, so a type of another package,
C imports included, is built the same way. A type with more than one public constructor is built
through the one with the most parameters.

## What the hook writes

For each service, a field of the composition, in dependency order, so the services live as long as
the composition does and allocate nothing of their own. A parameter of an interface type is given
`Interface<I>.Of(ref field)`, and a `ref` parameter a `ref` to the field. A parameter no binding
and no service satisfies becomes a parameter of the composition's constructor, in order of first
need: the composition never invents a resource its caller must control, such as an allocator.

```csharp
var services = new Services(allocator);
services.Game().Run();
```

A parameter of type `Factory<T>` is given a factory that builds a new `T`, with its dependencies
resolved as for any other service, each time its `Create()` is called. It builds only `T`, so the
type that receives it still states in its constructor what it creates.

## A composition is a root

A composition exists only as a local variable of the method that creates it. Passing it as an
argument, storing it in a field, static or not, returning it, or capturing it in a closure is the
diagnostic `COMP0002`: a type reaching into the composition would be a service locator, its
dependencies hidden from its constructor. No service is ever given the composition itself.

## Diagnostics

| Code | Meaning |
|---|---|
| `COMP0001` | a dependency is missing, ambiguous or circular; the message names the constructor that asks for it and the chain that led there |
| `COMP0002` | a composition leaves the local variable of the method that created it |
