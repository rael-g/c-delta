static class Defaults
{
    [Export("hook"), Weak]
    public static int Hook() => 1;
}

static class Overrides
{
    [Export("hook")]
    public static int Hook() => 0;
}

static class Program
{
    static int Main() => Defaults.Hook();
}
