using CDelta;
using Std;
using System;

static class Program
{
    static unsafe int Main()
    {
        string path = "cdelta-std-file-open.tmp";
        if (File.Delete(path).IsError) return 1;
        Result<File, IoError> missing = File.Open(path, FileMode.Open, FileAccess.Read);
        if (!missing.IsError || missing.Error != IoError.NotFound) return 2;
        if (!File.Open(path, FileMode.CreateNew, FileAccess.Write).TryGet(out File created, out _)) return 3;
        if (created.Write("hello"u8).IsError) return 4;
        created.Dispose();
        Result<File, IoError> again = File.Open(path, FileMode.CreateNew, FileAccess.Write);
        if (!again.IsError || again.Error != IoError.AlreadyExists) return 5;

        if (!File.Open(path, FileMode.Append, FileAccess.Write).TryGet(out File appended, out _)) return 6;
        if (!appended.Seek(0, SeekOrigin.Begin).TryGet(out long moved, out _) || moved != 0) return 16;
        if (appended.Write(" world"u8).IsError) return 7;
        appended.Dispose();

        if (!File.Open(path, FileMode.OpenOrCreate, FileAccess.ReadWrite).TryGet(out File file, out _)) return 8;
        if (!file.Length().TryGet(out long length, out _) || length != 11) return 9;
        if (!file.Seek(-5, SeekOrigin.End).TryGet(out long position, out _) || position != 6) return 10;
        byte* word = stackalloc byte[5];
        if (file.ReadExactly(new Span<byte>(word, 5)).IsError || word[0] != (byte)'w') return 11;
        Result<long, IoError> before = file.Seek(-1, SeekOrigin.Begin);
        if (!before.IsError || before.Error != IoError.InvalidSeek) return 12;
        file.Dispose();

        if (!File.Open(path, FileMode.Truncate, FileAccess.Write).TryGet(out File empty, out _)) return 13;
        if (!empty.Length().TryGet(out length, out _) || length != 0) return 14;
        empty.Dispose();
        if (File.Delete(path).IsError) return 15;
        return 0;
    }
}
