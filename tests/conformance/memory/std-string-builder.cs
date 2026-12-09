using CDelta;
using Std;
using System;
using System.Text;

static class Program
{
    static int Splits()
    {
        int index = 0;
        foreach (string part in " a ,b,, c".Split(","))
        {
            if (index == 0 && part != " a " || index == 1 && part != "b" || index == 2 && part != "" || index == 3 && part != " c") return 1;
            index++;
        }

        if (index != 4) return 2;
        index = 0;
        foreach (string part in " a , ,b".Split(",", StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            if (index == 0 && part != "a" || index == 1 && part != "b") return 3;
            index++;
        }

        if (index != 2) return 4;
        index = 0;
        foreach (string part in "ab".Split(""))
        {
            if (part != "ab") return 5;
            index++;
        }

        foreach (string part in "".Split(",", StringSplitOptions.RemoveEmptyEntries)) return 6;
        return index == 1 ? 0 : 7;
    }

    static int Builds(IAllocator heap)
    {
        var builder = new StringBuilder(heap);
        Defer(() => builder.Dispose());
        if (builder.Length() != 0 || builder.AsString() != "") return 10;
        builder.Append("one two");
        foreach (Rune accented in "é") builder.Append(accented);
        if (builder.AsString() != "one twoé" || builder.Length() != 9) return 11;
        builder.Insert(0, "<");
        builder.Insert(4, ",");
        if (builder.AsString() != "<one, twoé") return 12;
        builder.Append(builder.AsString());
        if (builder.AsString() != "<one, twoé<one, twoé") return 13;
        builder.Insert(1, builder.AsString());
        if (builder.Length() != 44) return 14;
        builder.Clear();
        builder.Append("aXbXc");
        builder.Replace("X", "--");
        if (builder.AsString() != "a--b--c") return 15;
        builder.Replace("--", "");
        builder.Replace("zz", "y");
        if (builder.AsString() != "abc") return 16;
        builder.Remove(1, 1);
        if (builder.AsString() != "ac") return 17;
        if (!builder.EnsureCapacity(100).TryGet(out int reached, out _) || reached < 100 || builder.Capacity() != reached) return 18;
        if (Fmt.Write(Interface<IWriter>.Of(ref builder), $"{42}!").IsError) return 19;
        return builder.AsString() == "ac42!" ? 0 : 20;
    }

    static int Formats(IAllocator heap)
    {
        var builder = new StringBuilder(heap);
        builder.Append($"a{1}b{25,4}|{builder.Length()}");
        builder.AppendLine();
        builder.AppendLine("x");
        int result = builder.AsString() == "a1b  25|8\nx\n" ? 0 : 40;
        builder.Dispose();
        return result;
    }

    static int Main()
    {
        int splits = Splits();
        if (splits != 0) return splits;
        var c = new CAllocator();
        var debug = new DebugAllocator(Interface<IAllocator>.Of(ref c));
        int built = Builds(Interface<IAllocator>.Of(ref debug));
        if (built != 0) return built;
        int formatted = Formats(Interface<IAllocator>.Of(ref debug));
        if (formatted != 0) return formatted;
        int live = debug.LiveCount();
        debug.Dispose();
        return live == 0 ? 0 : 30;
    }
}
