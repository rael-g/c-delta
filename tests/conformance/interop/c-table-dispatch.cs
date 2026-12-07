using System.Runtime.CompilerServices;
using CDelta;

[Import("counter-table.h", IncludeDirs = ["headers"], Only = ["counter_"])]
static unsafe partial class C { }

[CTable(typeof(C.counter_table), CTableForm.Self, typeof(CounterBridge))]
interface ICounter
{
    int Get();

    void Add(int amount);
}

unsafe struct Bits
{
    public void* Self;
    public void* Table;
}

static unsafe class CounterBridge
{
    public static int Get(ICounter self)
    {
        C.counter_table* table = (C.counter_table*)Unsafe.BitCast<ICounter, Bits>(self).Self;
        return table->get(table);
    }

    public static void Add(ICounter self, int amount)
    {
        C.counter_table* table = (C.counter_table*)Unsafe.BitCast<ICounter, Bits>(self).Self;
        table->add(table, amount);
    }

    public static ICounter Of<T>(ref T value, ulong implemented) where T : struct, ICounter
    {
        C.counter_table* table = (C.counter_table*)Unsafe.AsPointer(ref value);
        table->get = &Slots<T>.Get;
        table->add = &Slots<T>.Add;
        table->size = (nuint)sizeof(C.counter_table);
        return Unsafe.BitCast<Bits, ICounter>(new Bits { Self = table });
    }
}

static unsafe class Slots<T> where T : struct, ICounter
{
    public static int Get(C.counter_table* self) => Unsafe.AsRef<T>(self).Get();

    public static void Add(C.counter_table* self, int amount) => Unsafe.AsRef<T>(self).Add(amount);
}

struct Tally : ICounter
{
    public int Total;

    public int Get() => Total;

    public void Add(int amount) => Total += amount;
}

static unsafe class Program
{
    static int Main()
    {
        Tally tally = default;
        ICounter counter = Interface<ICounter>.Of(ref tally);
        C.counter_table* table = (C.counter_table*)Unsafe.BitCast<ICounter, Bits>(counter).Self;
        counter.Add(2);
        bool dispatched = counter.Get() == 2 && tally.Total == 2;
        bool throughC = C.counter_bump(table, 3) == 5 && tally.Total == 5;
        bool carries = (nuint)table->size == (nuint)sizeof(C.counter_table) && (void*)table == (void*)&tally;
        return dispatched && throughC && carries ? 0 : 1;
    }
}
