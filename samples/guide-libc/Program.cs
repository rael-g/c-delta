using Std;
using Libc;

enum CountError { CannotOpen, ReadFailed }

[Import("stdio.h", Only = ["fopen", "fclose", "fgetc", "fputs", "ferror", "remove", "EOF"], Project = "Libc")]
static unsafe partial class C { }

static class Program
{
    static bool Save(CString path)
    {
        if (Api.Open(path, "wb") is not { } opened)
        {
            return false;
        }

        using Stream file = opened;
        return file.Write("one\ntwo\n") >= 0 && file.Write("three\n") >= 0;
    }

    static Result<int, CountError> CountLines(CString path)
    {
        if (Api.Open(path, "rb") is not { } opened)
        {
            return CountError.CannotOpen;
        }

        using Stream file = opened;
        int lines = 0;
        int next;
        while ((next = file.ReadByte()) != Api.Eof)
        {
            if (next == '\n')
            {
                lines++;
            }
        }

        if (file.HasError())
        {
            return CountError.ReadFailed;
        }

        return lines;
    }

    static Result Main()
    {
        Console.WriteLine($"saved {Save("lines.tmp")}").Try();
        Console.WriteLine($"lines {CountLines("lines.tmp").Try()}").Try();
        Console.WriteLine($"missing {CountLines("no-such-file.txt").IsError}").Try();
        _ = Api.Remove("lines.tmp");
        return default;
    }
}
