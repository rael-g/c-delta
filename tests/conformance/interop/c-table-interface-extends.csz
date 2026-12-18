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

interface IMoreCounter : ICounter
{
    int Twice();
}

interface IMoreContextCounter : IContextCounter
{
    int Twice();
}

static class Program
{
    static int Main() => 0;
}
