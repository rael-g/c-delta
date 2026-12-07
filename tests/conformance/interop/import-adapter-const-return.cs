[Import("returns.h", IncludeDirs = ["headers"], Only = ["rt_"])]
static unsafe partial class R { }

unsafe struct Holder
{
    public delegate*<nuint*, R.rt_part*> Parts;
}

static unsafe class Program
{
    public static delegate*<nuint*, R.rt_part*> Stored = &R.rt_parts;

    static int Total(delegate*<nuint*, R.rt_part*> parts)
    {
        nuint count = 0;
        R.rt_part* first = parts(&count);
        return (int)count + first[1].id;
    }

    static int Main()
    {
        int direct = Total(&R.rt_parts);
        var holder = new Holder { Parts = &R.rt_parts };
        delegate*<nuint*, R.rt_part*> local = &R.rt_parts;
        return direct == 9 && Total(holder.Parts) == 9 && Total(Stored) == 9 && Total(local) == 9 ? 0 : 1;
    }
}
