using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using CDelta;

[Import("counter-table.h", IncludeDirs = ["headers"], Only = ["counter_"])]
static unsafe partial class C { }

[CTable(typeof(C.counter_table), CTableForm.Self, typeof(CounterBridge))]
interface ICounter
{
    int Get();

    void Add(int amount);

    int Weigh(int amount)
    {
        return -amount;
    }
}

static unsafe class CounterBridge
{
    private const ulong WeighBit = 4;

    public static int Get(ICounter self)
    {
        C.counter_table* table = (C.counter_table*)Unsafe.BitCast<ICounter, nint>(self);
        return table->get(table);
    }

    public static void Add(ICounter self, int amount)
    {
        C.counter_table* table = (C.counter_table*)Unsafe.BitCast<ICounter, nint>(self);
        table->add(table, amount);
    }

    public static int Weigh(ICounter self, int amount)
    {
        C.counter_table* table = (C.counter_table*)Unsafe.BitCast<ICounter, nint>(self);
        return table->weigh == null ? -amount : table->weigh(table, amount);
    }

    public static ICounter Of<T>(ref T value, ulong implemented) where T : struct, ICounter
    {
        C.counter_table* table = (C.counter_table*)Unsafe.AsPointer(ref value);
        table->get = &Slots<T>.Get;
        table->add = &Slots<T>.Add;
        if ((implemented & WeighBit) != 0)
        {
            table->weigh = &Slots<T>.Weigh;
        }

        table->size = (nuint)sizeof(C.counter_table);
        return Unsafe.BitCast<nint, ICounter>((nint)table);
    }
}

static unsafe class Slots<T> where T : struct, ICounter
{
    public static int Get(C.counter_table* self) => Unsafe.AsRef<T>(self).Get();

    public static void Add(C.counter_table* self, int amount) => Unsafe.AsRef<T>(self).Add(amount);

    public static int Weigh(C.counter_table* self, int amount) => Unsafe.AsRef<T>(self).Weigh(amount);
}

[StructLayout(LayoutKind.Auto)]
struct Tally : ICounter
{
    public byte Flag;
    [Align(16)] public long Wide;
    public int Total;

    public int Get() => Total;

    public void Add(int amount) => Total += amount;
}

static unsafe class Program
{
    private const long WideValue = 1234567890123;

    static int Main()
    {
        Tally tally = default;
        ICounter counter = Interface<ICounter>.Of(ref tally);
        C.counter_table* table = (C.counter_table*)Unsafe.BitCast<ICounter, nint>(counter);
        bool atStart = (void*)table == (void*)&tally;
        tally.Flag = 7;
        tally.Wide = WideValue;
        counter.Add(2);
        return atStart && C.counter_bump(table, 3) == 5 && tally.Total == 5 && counter.Weigh(4) == -4 && tally.Wide == WideValue && tally.Flag == 7 ? 0 : 1;
    }
}
