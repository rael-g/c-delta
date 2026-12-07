using Helper;

static class Program
{
    static int Main() => 3;

    [Test]
    static void Probed()
    {
        if (Probe.Value() != 5) throw Panic("wrong value"u8);
    }
}
