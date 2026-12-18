using CDelta;
using Std;
using System;

static class Program
{
    static bool Is(Result<Void, IoError> result, IoError expected) =>
        !result.TryGet(out _, out IoError error) && error == expected;

    static int Files()
    {
        if (Directory.CreateDirectory("tree/inner").IsError) return 1;
        if (File.WriteAllText("tree/a", "alpha").IsError) return 2;
        if (!File.Exists("tree/a") || File.Exists("tree") || File.Exists("tree/missing")) return 3;
        if (!Directory.Exists("tree") || Directory.Exists("tree/a")) return 4;
        if (File.Copy("tree/a", "tree/b").IsError) return 5;
        if (!Is(File.Copy("tree/a", "tree/b"), IoError.AlreadyExists)) return 6;
        if (!Is(File.Move("tree/a", "tree/b"), IoError.AlreadyExists)) return 7;
        if (File.Move("tree/b", "tree/inner/c").IsError || File.Exists("tree/b")) return 8;
        if (!Is(File.Move("tree/b", "tree/d"), IoError.NotFound)) return 9;
        if (!File.OpenRead("tree/inner/c").TryGet(out File copy, out _)) return 10;
        Defer(() => copy.Dispose());
        if (!copy.GetStatus().TryGet(out FileStatus status, out _)) return 11;
        if (status.Kind != FileKind.File || status.Length != 5 || status.LastWriteTimeUnixNanoseconds <= 0) return 12;
        return 0;
    }

    static int Walk()
    {
        if (!Directory.EnumerateFileSystemEntries("tree").TryGet(out Directory.Enumerator entries, out _)) return 13;
        Defer(() => entries.Dispose());
        int files = 0;
        int directories = 0;
        while (true)
        {
            if (!entries.Next().TryGet(out DirectoryEntry? next, out _)) return 14;
            if (next is not { } entry) break;
            if (entry.Kind == FileKind.File && entry.Name == "a") files++;
            if (entry.Kind == FileKind.Directory && entry.Name == "inner") directories++;
        }

        if (!File.GetStatus("tree/a").TryGet(out FileStatus status, out _) || status.Kind != FileKind.File || status.Length != 5) return 20;
        if (!File.GetStatus("tree").TryGet(out FileStatus whole, out _) || whole.Kind != FileKind.Directory) return 21;
        if (!File.GetStatus("tree/none").IsError) return 22;
        return files == 1 && directories == 1 ? 0 : 15;
    }

    static int Remove()
    {
        if (!Is(Directory.Delete("tree", false), IoError.DirectoryNotEmpty)) return 16;
        if (!Is(Directory.Delete("tree/a", false), IoError.NotDirectory)) return 17;
        if (Directory.Delete("tree", true).IsError || Directory.Exists("tree")) return 18;
        return Is(Directory.Delete("tree", true), IoError.NotFound) ? 0 : 19;
    }

    static int Main()
    {
        int files = Files();
        if (files != 0) return files;
        int walked = Walk();
        if (walked != 0) return walked;
        return Remove();
    }
}
