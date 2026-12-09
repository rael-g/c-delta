interface IReader
{
    int Read();
}

interface IWriter
{
    int Write(int value);
}

struct Pipe : IReader, IWriter
{
    public int Read() => 0;

    public int Write(int value) => value;
}

static class P
{
    static int Main()
    {
        var pipe = new Pipe();
        IReader reader = Interface<IReader>.Of(ref pipe);
        IWriter writer = reader;
        return writer.Write(0);
    }
}
