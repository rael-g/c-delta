# Abstraction

C has function pointers and `void *`. C# has classes, virtual calls and boxing. CΔ has three
tools, in this order of preference, and none of them allocates.

## 1. A constrained generic: the compiler writes one copy per type

A type parameter with an interface constraint is resolved at compile time. The call to `Area` is
a direct call to the struct's own method, and it can be inlined.

In C that is a macro or a function taking a callback; in C# it is a generic method over an
interface, which boxes a struct unless it is constrained as here.

From `samples/guide-generics/generics.cs`:

```csharp
using Std;

interface IShape
{
    int Area();
}

struct Square : IShape
{
    public int Side;

    public readonly int Area() => Side * Side;
}

struct Rect : IShape
{
    public int Width;
    public int Height;

    public readonly int Area() => Width * Height;
}

static class Program
{
    static int TotalArea<T>(ReadOnlySpan<T> shapes) where T : IShape
    {
        int total = 0;
        foreach (T shape in shapes)
        {
            total += shape.Area();
        }

        return total;
    }

    static Result Main()
    {
        ReadOnlySpan<Square> squares = [new Square { Side = 2 }, new Square { Side = 3 }];
        ReadOnlySpan<Rect> rects = [new Rect { Width = 2, Height = 5 }];
        Console.WriteLine($"squares {TotalArea(squares)}").Try();
        Console.WriteLine($"rects {TotalArea(rects)}").Try();
        return default;
    }
}
```

`TotalArea` is compiled once for `Square` and once for `Rect`. There is no table and no pointer
to follow. This is the default choice.

## 2. An interface value: one call site, many implementations

When the implementation is only known at run time, or one variable must hold different types, an
interface value is a pointer to the struct and a pointer to a table of its functions.
`Interface<IShape>.Of(ref square)` makes one; it does not copy or allocate, and it is valid as
long as the struct it points to.

From `samples/guide-interfaces/interfaces.cs`:

```csharp
using Std;

interface IShape
{
    int Area();
}

struct Square : IShape
{
    public int Side;

    public readonly int Area() => Side * Side;
}

struct Rect : IShape
{
    public int Width;
    public int Height;

    public readonly int Area() => Width * Height;
}

static class Program
{
    static int TotalArea(ReadOnlySpan<IShape> shapes)
    {
        int total = 0;
        foreach (IShape shape in shapes)
        {
            total += shape.Area();
        }

        return total;
    }

    static Result Main()
    {
        Square square = new() { Side = 3 };
        Rect rect = new() { Width = 2, Height = 5 };
        ReadOnlySpan<IShape> shapes = [Interface<IShape>.Of(ref square), Interface<IShape>.Of(ref rect)];
        Console.WriteLine($"mixed {TotalArea(shapes)}").Try();
        return default;
    }
}
```

`TotalArea` is not generic, and the span holds a square and a rectangle side by side. The
conversion is spelled out because an implicit conversion from a struct to an interface would be a
copy to the heap in C#, and CΔ has no hidden allocation. This is how `IAllocator` is passed
throughout the guide.

## 3. A closed set: `[Union]`

When all the cases are known, a `[Union]` interface holds one of them by value, with a tag, and
`switch` must cover every one.

From `samples/guide-unions/unions.cs`:

```csharp
using Std;

[Union]
interface IShape
{
}

struct Square : IShape
{
    public int Side;
}

struct Rect : IShape
{
    public int Width;
    public int Height;
}

static class Program
{
    static int Area(IShape shape) => shape switch
    {
        Square square => square.Side * square.Side,
        Rect rect => rect.Width * rect.Height,
    };

    static Result Main()
    {
        ReadOnlySpan<IShape> shapes = [new Square { Side = 3 }, new Rect { Width = 2, Height = 5 }];
        int total = 0;
        foreach (IShape shape in shapes)
        {
            total += Area(shape);
        }

        Console.WriteLine($"union {total}").Try();
        return default;
    }
}
```

An `IShape` is the size of the largest member plus a tag, so the span above holds its values
themselves and needs no pointer to anything. Adding a
third struct to the set turns every `switch` that does not handle it into a compile error, which
is the point of closing the set. The implementing structs must be in the same package.

## Choosing

| You have | Use |
|---|---|
| one type per call, known at compile time | a constrained generic |
| unknown or mixed types, an open set, a plugin | `Interface<I>.Of` |
| a closed set of cases, data that is one of several shapes | `[Union]` |
