using CDelta;
using Std;
using Tables;

[Import("tables.h", Only = ["counter_", "sink_", "source_", "job_", "JOB_", "bag_", "token_", "BAG_", "log_", "holder_"], Project = "Tables")]
public static unsafe partial class Raw { }

struct Counter : ICounter
{
    public int Total;

    public int Get() => Total;

    public Result<int, StatusError> Add(int amount)
    {
        Total += amount;
        return Total;
    }

    public int Describe(CString label) => label.AsSpan()[0];
}

struct PlainCounter : ICounter
{
    public int Total;

    public int Get() => Total;

    public Result<int, StatusError> Add(int amount)
    {
        Total += amount;
        return Total;
    }
}

struct Sink : ISink
{
    public int Sum;
    public int Urgent;

    public void Put(int value, bool urgent)
    {
        Sum += value;
        Urgent += urgent ? 1 : 0;
    }
}

struct FlushingSink : ISink
{
    public int Sum;

    public void Put(int value, bool urgent) => Sum += value;

    public int Flush() => Sum;
}

struct Source : ISource
{
    private const int SourceLength = 3;

    public int Position;

    public int Read() => ++Position;

    public int Remaining() => SourceLength - Position;
}

struct RewindingSource : ISource
{
    private const int SourceLength = 3;

    public int Position;
    public int Rewound;

    public int Read() => ++Position;

    public int Remaining() => SourceLength - Position;

    public int Rewind()
    {
        Rewound++;
        return 100;
    }
}

struct Bag : IBag
{
    public int Wrapped;

    public int Sum(ReadOnlySpan<int> items)
    {
        int total = 0;
        foreach (int item in items)
        {
            total += item;
        }

        return total;
    }

    public Token Wrap(int value)
    {
        Wrapped++;
        return Api.Make(value + 1);
    }

    public int Peek(Token token) => token.Value();

    public Result<Token, StatusError> Mint() => Api.Make(7);

    public int Mode(BagMode mode, int level) => (int)mode * 10 + level + 100;

    public int Label(CString text, CString? extra) => text.AsSpan()[0] + (extra.HasValue ? extra.Value.AsSpan()[0] : 1);
}

struct Logger : ILog
{
    public int Sum;

    public void Write(int value) => Sum += value;
}

struct FlushingLogger : ILog
{
    public int Sum;

    public void Write(int value) => Sum += value;

    public int Flush() => Sum * 100;
}

static unsafe class Program
{
    private const int LogNativeSum = 6;
    private const int LogNativeFlushed = 60;
    private const int LogDriven = 600;
    private const int LogAbsent = -1;
    private const int HolderTag = 5;
    private const int HeldSum = 9;

    private const int BagNativeSum = 9;
    private const int BagNativeWrapped = 42;
    private const int BagNativeMode = 14;
    private const int BagLabelWithExtra = 146;
    private const int BagLabelAlone = 81;
    private const int BagDriven = 6 + 11 * 10 + 7 * 1000 + 114 * 10000 + 82 * 1000000;

    private const int NativeSum = 7;
    private const int LabelA = 65;
    private const int OverLimit = 200;
    private const int CounterWithLabel = 7090;
    private const int CounterWithoutLabel = 7001;
    private const int SinkCount = 4;
    private const int SinkSum = 6;
    private const int SinkUrgent = 2;
    private const int SourceLength = 3;
    private const int SourceWithoutRewind = 59;
    private const int SourceWithRewind = 160;

    static int Native()
    {
        ICounter counter = Api.Native();
        Result<int, StatusError> added = counter.Add(5);
        if (added.IsError || added.Value != 5 || counter.Get() != 5 || counter.Describe("A") != LabelA)
        {
            return 1;
        }

        if (!counter.Add(OverLimit).IsError)
        {
            return 2;
        }

        ICounter old = Api.Old();
        return old.Describe("A") == 0 && old.Add(2).Value == 2 && old.Get() == 2 ? 0 : 3;
    }

    static int SelfForm()
    {
        Counter described = default;
        ICounter counter = Interface<ICounter>.Of(ref described);
        PlainCounter plain = default;
        ICounter bare = Interface<ICounter>.Of(ref plain);
        bool ok = Api.Drive(counter) == CounterWithLabel && described.Total == NativeSum
            && Api.Drive(bare) == CounterWithoutLabel && plain.Total == NativeSum
            && counter.Get() == NativeSum && counter.Describe("A") == LabelA
            && bare.Describe("A") == 0;
        return ok ? 0 : 4;
    }

    static int ContextForm()
    {
        void* context = Raw.sink_native_context();
        ISink native = SinkBridge.FromRaw(Raw.sink_native_table(), context);
        native.Put(5, true);
        native.Put(2, false);
        if (native.Flush() != 0 || Raw.sink_native_sum() != NativeSum || Raw.sink_native_urgent() != 1)
        {
            return 5;
        }

        Sink sink = default;
        FlushingSink flushing = default;
        bool ok = Api.Run(Interface<ISink>.Of(ref sink), SinkCount) == -1 && sink.Sum == SinkSum && sink.Urgent == SinkUrgent
            && Api.Run(Interface<ISink>.Of(ref flushing), SinkCount) == SinkSum && flushing.Sum == SinkSum;
        return ok ? 0 : 6;
    }

    static int ObjectForm()
    {
        ISource native = Api.Open();
        if (native.Read() != 1 || native.Remaining() != 2 || native.Rewind() != 0)
        {
            return 7;
        }

        Source plain = default;
        RewindingSource rewinding = default;
        bool ok = Api.Drain(Interface<ISource>.Of(ref plain)) == SourceWithoutRewind
            && Api.Drain(Interface<ISource>.Of(ref rewinding)) == SourceWithRewind
            && plain.Position == SourceLength && rewinding.Rewound == 1;
        return ok ? 0 : 8;
    }

    static int Bag()
    {
        IBag native = Api.BagNative();
        Token wrapped = native.Wrap(21);
        Result<Token, StatusError> minted = native.Mint();
        bool ok = native.Sum([4, 5]) == BagNativeSum && wrapped.Value() == BagNativeWrapped && native.Peek(wrapped) == BagNativeWrapped
            && !minted.IsError && minted.Value.Value() == 3 && native.Mode(BagMode.Fast, 4) == BagNativeMode
            && native.Label("Q", "A") == BagLabelWithExtra && native.Label("Q", null) == BagLabelAlone;
        wrapped.Dispose();
        if (!minted.IsError)
        {
            minted.Value.Dispose();
        }

        if (!ok)
        {
            return 9;
        }

        Bag mine = default;
        return Api.BagDrive(Interface<IBag>.Of(ref mine)) == BagDriven && mine.Wrapped == 1 ? 0 : 10;
    }

    static int ContextInField()
    {
        ILog native = Api.LogNative();
        native.Write(4);
        native.Write(2);
        if (Raw.log_native_sum() != LogNativeSum || native.Flush() != LogNativeFlushed)
        {
            return 11;
        }

        Logger plain = default;
        FlushingLogger flushing = default;
        bool ok = Api.LogDrive(Interface<ILog>.Of(ref plain)) == LogAbsent && plain.Sum == LogNativeSum
            && Api.LogDrive(Interface<ILog>.Of(ref flushing)) == LogDriven && flushing.Sum == LogNativeSum;
        return ok ? 0 : 12;
    }

    static int InField()
    {
        Raw.bag_holder holder = default;
        Api.HolderMake(out holder);
        IBag held = holder.Bag();
        return holder.tag == HolderTag && held.Sum([4, 5]) == HeldSum ? 0 : 13;
    }

    static int Main()
    {
        int failed = Native();
        failed = failed != 0 ? failed : SelfForm();
        failed = failed != 0 ? failed : ContextForm();
        failed = failed != 0 ? failed : ObjectForm();
        failed = failed != 0 ? failed : Bag();
        failed = failed != 0 ? failed : ContextInField();
        failed = failed != 0 ? failed : InField();
        return failed;
    }
}
