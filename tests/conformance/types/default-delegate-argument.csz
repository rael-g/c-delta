delegate int Mapper(int value);

struct Holder
{
    public Mapper Map;
    public bool Has;
}

static class P
{
    static int Apply(bool use, Mapper map, int value) => use ? map(value) : value;

    static Holder Wrap(Mapper map) => new Holder { Map = map, Has = true };

    static int Main()
    {
        if (Apply(false, default, 5) != 5) return 1;
        if (Apply(true, static value => value + 1, 5) != 6) return 2;
        Holder held = Wrap(default);
        if (!held.Has) return 3;
        return 0;
    }
}
