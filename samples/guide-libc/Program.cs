using Std;
using Libc;

enum CountError { CannotOpen, ReadFailed }

[Import("stdio.h", Only = ["fopen", "fclose", "fgetc", "ferror", "EOF"], Project = "Libc")]
static unsafe partial class C { }

static class Program
{
    static Result<int, CountError> CountLines(CString path)
    {
        if (Api.Open(path, "rb") is not { } opened)
        {
            return CountError.CannotOpen;
        }

        Stream file = opened;
        Defer(() => file.Dispose());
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
        Console.WriteLine($"lines {CountLines("three-lines.txt").Try()}").Try();
        Console.WriteLine($"missing {CountLines("no-such-file.txt").IsError}").Try();
        return default;
    }
}
