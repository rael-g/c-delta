namespace Lib;

[Import("twice.h")]
static partial class Native
{
}

public static class Numbers
{
    public static int Double(int value) => Native.twice(value);

    internal static int Hidden() => 1;

    public static T Same<T>(T value) => value;
}

internal static class Shared
{
    public static int Value<T>(T value) => 20;
}

public static class LibShared
{
    public static int Value() => Shared.Value(new Marker()) + Shared.Value(1);

    [Export("lib_value")]
    static int Exported() => Value();
}

internal struct Marker
{
}

[Export("lib_color")]
public enum Color
{
    Red,
}

[Export("lib_point")]
public struct Point
{
    public int X;
    public Color Tint;
}
