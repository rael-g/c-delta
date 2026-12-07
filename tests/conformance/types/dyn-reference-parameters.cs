interface IPort
{
    void Swap(ref int left, ref int right);

    bool Query(int id, out int info);

    int Twice(in int value);
}

struct Port : IPort
{
    public int Calls;

    public void Swap(ref int left, ref int right)
    {
        Calls++;
        int held = left;
        left = right;
        right = held;
    }

    public bool Query(int id, out int info)
    {
        Calls++;
        info = id * 10;
        return id > 0;
    }

    public int Twice(in int value)
    {
        Calls++;
        return value * 2;
    }
}

static class P
{
    static int Main()
    {
        var port = new Port();
        var view = Interface<IPort>.Of(ref port);
        int left = 1;
        int right = 2;
        view.Swap(ref left, ref right);
        if (left != 2 || right != 1) return 1;
        if (!view.Query(4, out int info) || info != 40) return 2;
        int value = 21;
        if (view.Twice(in value) != 42) return 3;
        return port.Calls - 3;
    }
}
