using System.Runtime.CompilerServices;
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

unsafe struct Bits
{
    public void* Self;
    public void* Table;
}

static unsafe class CounterBridge
{
    private const ulong WeighBit = 4;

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

    public static int Weigh(ICounter self, int amount)
    {
        C.counter_table* table = (C.counter_table*)Unsafe.BitCast<ICounter, Bits>(self).Self;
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
        return Unsafe.BitCast<Bits, ICounter>(new Bits { Self = table });
    }
}

static unsafe class Slots<T> where T : struct, ICounter
{
    public static int Get(C.counter_table* self) => Unsafe.AsRef<T>(self).Get();

    public static void Add(C.counter_table* self, int amount) => Unsafe.AsRef<T>(self).Add(amount);

    public static int Weigh(C.counter_table* self, int amount) => Unsafe.AsRef<T>(self).Weigh(amount);
}

struct Tally : ICounter
{
    public int Total;

    public int Get() => Total;

    public void Add(int amount) => Total += amount;

    public int Weigh(int amount) => amount * 2;
}

struct Bare : ICounter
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
        Bare bare = default;
        ICounter other = Interface<ICounter>.Of(ref bare);
        C.counter_table* bareTable = (C.counter_table*)Unsafe.BitCast<ICounter, Bits>(other).Self;
        bool weighs = counter.Weigh(4) == 8 && other.Weigh(4) == -4 && table->weigh != null && bareTable->weigh == null;
        bool carries = (nuint)table->size == (nuint)sizeof(C.counter_table) && (void*)table == (void*)&tally;
        return dispatched && throughC && carries && weighs ? 0 : 1;
    }
}
