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
