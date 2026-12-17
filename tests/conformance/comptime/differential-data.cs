using System;
using System.Runtime.CompilerServices;

struct Point
{
    public int X;
    public int Y;
}

enum Shade
{
    Dark = 2,
    Light = 9,
}

struct Eight
{
    public int[] Items = new int[8];
}

static class Program
{
    static Point Walk()
    {
        var point = new Point();
        for (int i = 0; i < 10; i++)
        {
            if (i % 3 == 0) continue;
            point.X += i;
            point.Y ^= i * 7;
        }
        return point;
    }

    static Eight Fibonacci()
    {
        var items = new Eight();
        items.Items[0] = 1;
        items.Items[1] = 1;
        for (int i = 2; i < 8; i++) items.Items[i] = items.Items[i - 1] + items.Items[i - 2];
        return items;
    }

    static Shade Pick()
    {
        Shade shade = Shade.Dark;
        for (int i = 0; i < 5; i++) shade = shade == Shade.Dark ? Shade.Light : Shade.Dark;
        return shade;
    }

    static int Closures()
    {
        Func<int, int> square = value => value * value;
        int total = 0;
        for (int i = 0; i < 6; i++) total += square(i);
        return total;
    }

    static int Text()
    {
        ReadOnlySpan<byte> text = "differential"u8;
        int total = 0;
        foreach (byte item in text) total = total * 31 % 100003 + item;
        return total;
    }

    static int Switches()
    {
        int total = 0;
        for (int i = 0; i < 12; i++)
            total += i switch { 0 => 1, < 4 => 10, 7 => 100, _ => 3 };
        return total;
    }

    static int Main() => 0;
}
