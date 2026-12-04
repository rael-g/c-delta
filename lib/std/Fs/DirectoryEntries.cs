using System;

namespace Std;

public static unsafe partial class Directory
{
#if OS_WINDOWS || OS_FREESTANDING || OS_WASI || OS_FREEBSD
    public static Result<Void, IoError> Delete(string path, bool recursive)
    {
        CompileError("Directory.Delete needs Linux or macOS"u8);
        return default;
    }

    public static bool Exists(string path)
    {
        CompileError("Directory.Exists needs Linux or macOS"u8);
        return false;
    }
#else
    [DllImport("c")]
    private static extern int rmdir(byte* path);

    [DllImport("c")]
    private static extern int unlink(byte* path);

    public static Result<Void, IoError> Delete(string path, bool recursive)
    {
        byte* terminated = stackalloc byte[NativePath.Capacity];
        NativePath.Terminate(path, terminated).Try();
        NativeStatus status = default;
        if (!NativeStat.At(terminated, false, &status))
        {
            return Errno.ToError(CInterop.Errno());
        }

        if (NativeStat.Kind(status.Mode) == FileKind.SymbolicLink && Exists(path))
        {
            return Remove(unlink(terminated));
        }

        ReadOnlySpan<byte> bytes = path;
        return recursive ? DeleteTree(terminated, bytes.Length) : RemoveEmpty(terminated);
    }

    public static bool Exists(string path)
    {
        byte* terminated = stackalloc byte[NativePath.Capacity];
        if (NativePath.Terminate(path, terminated).IsError)
        {
            return false;
        }

        NativeStatus status = default;
        return NativeStat.At(terminated, true, &status) && NativeStat.Kind(status.Mode) == FileKind.Directory;
    }

    private static Result<Void, IoError> Remove(int outcome)
    {
        if (outcome != 0)
        {
            return Errno.ToError(CInterop.Errno());
        }

        return default;
    }

    private static Result<Void, IoError> RemoveEmpty(byte* path)
    {
        if (rmdir(path) == 0)
        {
            return default;
        }

        int code = CInterop.Errno();
        if (code == Errno.Exists)
        {
            return IoError.DirectoryNotEmpty;
        }

        return Errno.ToError(code);
    }

    private static Result<Void, IoError> DeleteTree(byte* path, int length)
    {
        DirectoryStream entries = DirectoryStream.Open(path).Try();
        Result<Void, IoError> emptied = DeleteEntries(ref entries, path, length);
        entries.Dispose();
        path[length] = 0;
        emptied.Try();
        return RemoveEmpty(path);
    }

    private static Result<Void, IoError> DeleteEntries(ref DirectoryStream entries, byte* path, int length)
    {
        while (entries.MoveNext().Try())
        {
            ReadOnlySpan<byte> name = new Span<byte>(entries._name, entries._length);
            int end = length + 1 + name.Length;
            if (end >= NativePath.Capacity)
            {
                return IoError.NameTooLong;
            }

            path[length] = Separator;
            Mem.Copy(name, new Span<byte>(path + length + 1, name.Length));
            path[end] = 0;
            if (entries._kind == FileKind.Directory)
            {
                DeleteTree(path, end).Try();
            }
            else
            {
                Remove(unlink(path)).Try();
            }
        }

        return default;
    }
#endif
}
