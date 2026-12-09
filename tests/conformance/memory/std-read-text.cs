using CDelta;
using Std;
using System;

static class Program
{
    private const string Path = "cdelta-std-read-text.tmp";

    static bool Reads(IAllocator heap, ReadOnlySpan<byte> written, string expected)
    {
        if (File.WriteAllBytes(Path, written).IsError) return false;
        if (!File.ReadAllText(heap, Path).TryGet(out string text, out _)) return false;
        bool same = text == expected;
        heap.Free(text);
        return same;
    }

    static unsafe int Main()
    {
        var c = new CAllocator();
        var debug = new DebugAllocator(Interface<IAllocator>.Of(ref c));
        IAllocator heap = Interface<IAllocator>.Of(ref debug);
        if (!Reads(heap, "plain"u8, "plain")) return 1;
        if (!Reads(heap, "﻿marked"u8, "marked")) return 2;
        if (!Reads(heap, "﻿"u8, "")) return 3;
        if (!Reads(heap, "ab"u8, "ab")) return 4;
        byte* wide = stackalloc byte[4];
        wide[0] = 0xFF;
        wide[1] = 0xFE;
        wide[2] = 0x61;
        wide[3] = 0;
        if (File.WriteAllBytes(Path, new ReadOnlySpan<byte>(wide, 4)).IsError) return 5;
        if (File.ReadAllText(heap, Path).TryGet(out _, out IoError error) || error != IoError.InvalidUtf8) return 6;
        if (File.Delete(Path).IsError) return 7;
        int live = debug.LiveCount();
        debug.Dispose();
        return live == 0 ? 0 : 8;
    }
}
