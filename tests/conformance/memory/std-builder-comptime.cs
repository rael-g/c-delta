using Std;

static class Program
{
    static int BuiltLength()
    {
        var text = new StringBuilder(Builtin.ComptimeAllocator);
        text.Append($"field{1}");
        text.Append(";");
        text.Insert(0, "int ");
        int length = text.Length();
        text.Dispose();
        return length;
    }

    static int Doubled(IAllocator allocator)
    {
        var text = new StringBuilder(allocator);
        text.Append("abcd");
        text.Insert(1, text.AsString());
        int result = text.AsString() == "aabcdbcd" ? 1 : 0;
        text.Dispose();
        return result;
    }

    static int Main()
    {
        if (Comptime(() => BuiltLength()) != 11)
        {
            return 1;
        }

        if (Comptime(() => Doubled(Builtin.ComptimeAllocator)) != 1)
        {
            return 2;
        }

        var heap = new CAllocator();
        return Doubled(Interface<IAllocator>.Of(ref heap)) == 1 ? 0 : 3;
    }
}
