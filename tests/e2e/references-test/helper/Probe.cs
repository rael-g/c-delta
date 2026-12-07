namespace Helper;

[Import("probe.h")]
static partial class Native
{
}

public static class Probe
{
    public static int Value() => Native.probe_value();
}
