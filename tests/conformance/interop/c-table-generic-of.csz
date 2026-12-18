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
    static ICounter Wrap<T>(ref T value) where T : struct, ICounter
    {
        return Interface<ICounter>.Of(ref value);
    }

    static int Main()
    {
        Tally tally = default;
        Bare bare = default;
        ICounter counter = Wrap(ref tally);
        ICounter other = Wrap(ref bare);
        C.counter_table* table = (C.counter_table*)Unsafe.BitCast<ICounter, nint>(counter);
        C.counter_table* bareTable = (C.counter_table*)Unsafe.BitCast<ICounter, nint>(other);
        counter.Add(2);
        bool dispatched = counter.Get() == 2 && tally.Total == 2 && C.counter_bump(table, 3) == 5;
        bool weighs = counter.Weigh(4) == 8 && other.Weigh(4) == -4 && table->weigh != null && bareTable->weigh == null;
        return dispatched && weighs ? 0 : 1;
    }
}
