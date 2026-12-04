using Lib;
using Middle;

public static class App
{
    public static int Answer() => Sum.Doubled(10, 11);

    static int Main() => Answer() == Numbers.Double(21) && Shared.Value(new Marker()) + LibShared.Value() == 42 ? 7 : 1;

    [Export("app_x")]
    static int X(Point point) => point.X;

    [Export("app_value")]
    static int Exported() => Answer();
}

internal static class Shared
{
    public static int Value<T>(T value) => 2;
}

internal struct Marker
{
}
