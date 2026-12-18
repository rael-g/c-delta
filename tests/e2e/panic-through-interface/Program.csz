using Std;

namespace Sample;

interface IBoom
{
    void Go(int x);
}

struct Boom : IBoom
{
    public void Go(int x)
    {
        if (x > 0) throw Panic("boom"u8);
    }
}

static class Program
{
    static int Main()
    {
        var boom = new Boom();
        IBoom through = Interface<IBoom>.Of(ref boom);
        through.Go(1);
        return 0;
    }
}
