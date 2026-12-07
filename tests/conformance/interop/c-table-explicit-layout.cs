using System.Runtime.InteropServices;
using CDelta;

[Import("counter-table.h", IncludeDirs = ["headers"], Only = ["counter_"])]
static unsafe partial class C { }

[CTable(typeof(C.counter_table), CTableForm.Self, typeof(CounterBridge))]
interface ICounter
{
    int Get();
}

[CTable(typeof(C.counter_table), CTableForm.Context, typeof(CounterBridge))]
interface IContextCounter
{
    int Get();
}

static class CounterBridge
{
    public static int Get(ICounter self) => 0;

    public static int Get(IContextCounter self) => 0;
}

[StructLayout(LayoutKind.Explicit)]
struct Fixed : ICounter
{
    [FieldOffset(0)] public int Total;

    public int Get() => Total;
}

[StructLayout(LayoutKind.Explicit)]
struct FixedWithContext : IContextCounter
{
    [FieldOffset(0)] public int Total;

    public int Get() => Total;
}

static class Program
{
    static int Main() => 0;
}
