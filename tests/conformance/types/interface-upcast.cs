interface IReader
{
    int Read();
}

interface IWriter
{
    int Write(int value);
}

interface IChannel : IReader, IWriter
{
    int Both(int value);
}

interface IDeep : IChannel
{
    int Deep();
}

struct Pipe : IDeep
{
    public int Stored;

    public int Read() => Stored;

    public int Write(int value)
    {
        Stored = value;
        return value;
    }

    public int Both(int value) => Write(value) + Read();

    public int Deep() => Stored * 10;
}

interface IBox<T>
{
    T Get();
}

interface IBoxSet<T> : IBox<T>
{
    void Set(T value);
}

struct Cell : IBoxSet<int>
{
    public int Value;

    public int Get() => Value;

    public void Set(int value) => Value = value;
}

static class P
{
    static int Take(IBox<int> box) => box.Get();

    static int ReadIt(IReader reader) => reader.Read();

    static IWriter WriterOf(IChannel channel) => channel;

    static int Main()
    {
        var pipe = new Pipe();
        IDeep deep = Interface<IDeep>.Of(ref pipe);
        IChannel channel = deep;
        IWriter writer = WriterOf(channel);
        if (writer.Write(4) != 4) return 1;
        if (ReadIt(channel) != 4) return 2;
        if (ReadIt(deep) != 4) return 3;
        IReader reader = deep;
        pipe.Stored = 9;
        if (reader.Read() != 9) return 4;
        if (channel.Both(1) != 2) return 5;
        var cell = new Cell();
        IBoxSet<int> settable = Interface<IBoxSet<int>>.Of(ref cell);
        settable.Set(7);
        IBox<int> box = settable;
        if (box.Get() != 7) return 6;
        cell.Value = 8;
        if (Take(settable) != 8) return 7;
        return 0;
    }
}
