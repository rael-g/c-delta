using CDelta;
using Std;
using System;
using System.Runtime.CompilerServices;
using System.Text;

[Flags]
enum Access : byte { Read = 1, Write = 2, Execute = 4 }

[Flags]
enum Mode { None = 0, On = 1 }

[Union]
interface IShape;

struct Circle : IShape
{
    public int Radius;
}

struct Rect : IShape
{
    public int Width;
    public int Height;
}

struct Triple
{
    public int[] Items = new int[3];
}

struct Held
{
    public byte[] Data = new byte[2];
}

static class Program
{
    static unsafe int Main()
    {
        byte* storage = stackalloc byte[256];
        var buffer = new Span<byte>(storage, 256);
        int? some = 7;
        int? none = null;
        if (!Is(string.Format(buffer, $"[{some}][{none}][{some,3}]"), "[7][][  7]")) return 1;
        IShape shape = new Rect { Width = 2, Height = 3 };
        if (!Is(string.Format(buffer, $"{shape}"), "Rect { Width = 2, Height = 3 }")) return 2;
        Triple triple = default;
        triple.Items[1] = 5;
        Held held = default;
        held.Data[1] = 9;
        if (!Is(string.Format(buffer, $"{triple} {held}"), "Triple { Items = [0, 5, 0] } Held { Data = [0, 9] }")) return 3;
        if (!Is(string.Format(buffer, $"{Access.Read | Access.Execute}; {(Access)9}; {(Access)0}; {Mode.None}; {Mode.On}; {Access.Write:D}"), "Read, Execute; 9; 0; None; On; 2")) return 4;
        if (!Is(string.Format(buffer, $"{(1, "two")}"), "(1, two)")) return 5;
        foreach (Rune rune in "é\U0001F600")
        {
            Console.Write($"{rune}|");
        }

        return 0;
    }

    static bool Is(Result<string> made, string expected)
    {
        if (!made.TryGet(out string text, out _)) return false;
        if (text == expected) return true;
        Console.WriteLine(text);
        return false;
    }
}
