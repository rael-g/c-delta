using CDelta;
using Std;
using System;

static class Program
{
    static unsafe bool Combines(IAllocator allocator, string first, string second, string expected)
    {
        string joined = Path.Combine(allocator, first, second).Value;
        bool same = joined == expected;
        fixed (byte* start = joined.Bytes)
        {
            allocator.Free(new Span<byte>(start, joined.Bytes.Length));
        }

        return same;
    }

    static int Main()
    {
        if (Path.GetFileName("a/b/c.txt") != "c.txt" || Path.GetFileName("c") != "c" || Path.GetFileName("a/") != "") return 1;
        if (Path.GetExtension("a/b.tar.gz") != ".gz" || Path.GetExtension("a.d/b") != "" || Path.GetExtension("b.") != "" || Path.GetExtension(".rc") != ".rc") return 2;
        if (Path.GetFileNameWithoutExtension("a/b.tar.gz") != "b.tar" || Path.GetFileNameWithoutExtension("b.") != "b") return 3;
        if (Path.GetDirectoryName("/").HasValue || Path.GetDirectoryName("").HasValue) return 4;
        if (Path.GetDirectoryName("file").Value != "" || Path.GetDirectoryName("/file").Value != "/") return 5;
        if (Path.GetDirectoryName("a/b/").Value != "a/b" || Path.GetDirectoryName("a//b").Value != "a") return 6;
        if (!Path.IsPathRooted("/a") || Path.IsPathRooted("a") || Path.IsPathRooted("")) return 7;
        var c = new CAllocator();
        var debug = new DebugAllocator(Interface<IAllocator>.Of(ref c));
        IAllocator allocator = Interface<IAllocator>.Of(ref debug);
        if (!Combines(allocator, "a", "b", "a/b") || !Combines(allocator, "a/", "b", "a/b") || !Combines(allocator, "a", "/b", "/b")) return 8;
        if (!Combines(allocator, "", "b", "b") || !Combines(allocator, "a", "", "a")) return 9;
        return debug.LiveCount() == 0 ? 0 : 10;
    }
}
