using CDelta;
using Std;
using Tables;

[Import("tables.h", Only = ["counter_", "sink_", "source_", "job_", "JOB_"], Project = "Tables")]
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

static unsafe class Program
{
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

    static int Main()
    {
        int failed = Native();
        failed = failed != 0 ? failed : SelfForm();
        failed = failed != 0 ? failed : ContextForm();
        failed = failed != 0 ? failed : ObjectForm();
        return failed;
    }
}
