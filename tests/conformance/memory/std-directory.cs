using CDelta;
using System;
using Std;

static class Program
{
    private const string Root = "std-directory.tmp";

    static Result Run()
    {
        var c = new CAllocator();
        var debug = new DebugAllocator(Interface<IAllocator>.Of(ref c));
        IAllocator heap = Interface<IAllocator>.Of(ref debug);
        Directory.CreateDirectory("std-directory.tmp/one//two/").Try();
        Directory.CreateDirectory("std-directory.tmp/one").Try();
        File.WriteAllText("std-directory.tmp/one/two/note", "hello").Try();
        Span<byte> note = File.ReadAllBytes(heap, "std-directory.tmp/one/two/note").Try();
        string text = note.Length == 5 ? "five" : "other";
        Mem.FreeSpan<byte>(heap, note);
        _ = Console.WriteLine(text);
        _ = Console.WriteLine($"{Directory.CreateDirectory("std-directory.tmp/one/two/note").IsError}");
        string start = Directory.GetCurrentDirectory(heap).Try();
        Directory.SetCurrentDirectory(Root).Try();
        bool readable = File.OpenRead("one/two/note").TryGet(out File reopened, out _);
        if (readable) reopened.Dispose();
        _ = Console.WriteLine($"{!readable}");
        Directory.SetCurrentDirectory(start).Try();
        heap.Free(start);
        File.Delete("std-directory.tmp/one/two/note").Try();
        debug.Dispose();
        return default;
    }

    static int Main() => Run().IsError ? 1 : 0;
}
