using Lib;
using Middle;

public static class App
{
    public static int Answer() => Sum.Doubled(10, 11);

    static int Main() => Answer() == Numbers.Double(21) ? 7 : 1;
}
