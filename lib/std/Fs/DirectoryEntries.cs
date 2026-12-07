using System;

namespace Std;

public static unsafe partial class Directory
{
#if OS_FREESTANDING || OS_WASI || OS_FREEBSD
    /// <summary>Deletes the directory, with its contents when <c>recursive</c>; a link is removed and not followed.</summary>
    public static Result<Void, IoError> Delete(string path, bool recursive)
    {
        CompileError("Directory.Delete needs Linux or macOS"u8);
        return default;
    }

    /// <summary>Returns whether <c>path</c> is a directory, false on any error.</summary>
    public static bool Exists(string path)
    {
        CompileError("Directory.Exists needs Linux or macOS"u8);
        return false;
    }
#elif !OS_WINDOWS
    [DllImport("c")]
    private static extern int rmdir(byte* path);

    [DllImport("c")]
    private static extern int unlink(byte* path);

    /// <summary>Deletes the directory, with its contents when <c>recursive</c>; a link is removed and not followed.</summary>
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

    /// <summary>Returns whether <c>path</c> is a directory, false on any error.</summary>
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
        Enumerator entries = Enumerator.Open(path).Try();
        Result<Void, IoError> emptied = DeleteEntries(ref entries, path, length);
        entries.Dispose();
        path[length] = 0;
        emptied.Try();
        return RemoveEmpty(path);
    }

    private static Result<Void, IoError> DeleteEntries(ref Enumerator entries, byte* path, int length)
    {
        while (entries.Next().Try() is { } entry)
        {
            ReadOnlySpan<byte> name = entry.Name;
            int end = length + 1 + name.Length;
            if (end >= NativePath.Capacity)
            {
                return IoError.NameTooLong;
            }

            path[length] = Separator;
            Mem.Copy(name, new Span<byte>(path + length + 1, name.Length));
            path[end] = 0;
            if (entry.Kind == FileKind.Directory)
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

static unsafe class DirectoryEntriesTests
{
    [DllImport("c")]
    private static extern int symlink(byte* target, byte* link);

#if !OS_WINDOWS
    [Test]
    static Result DeleteOfAnEmptyDirectory()
    {
        byte* a = stackalloc byte[TestDir.Capacity];
        byte* b = stackalloc byte[TestDir.Capacity];
        string dir = TestDir.Fresh(a, "delete-empty").Try();
        string child = TestDir.Child(b, dir, "child").Try();
        Directory.CreateDirectory(child).Try();
        Assert.False(Directory.Delete(child, false).IsError).Try();
        Assert.False(Directory.Exists(child)).Try();
        Assert.Error(IoError.NotFound, Directory.Delete(child, false)).Try();
        Assert.Error(IoError.NotFound, Directory.Delete(child, true)).Try();
        TestDir.Remove(dir);
        return default;
    }
#endif

#if !OS_WINDOWS
    [Test]
    static Result NonRecursiveDeleteOfAFullDirectoryFails()
    {
        byte* a = stackalloc byte[TestDir.Capacity];
        byte* b = stackalloc byte[TestDir.Capacity];
        string dir = TestDir.Fresh(a, "delete-full").Try();
        string file = TestDir.Child(b, dir, "f").Try();
        File.WriteAllText(file, "x").Try();
        Assert.Error(IoError.DirectoryNotEmpty, Directory.Delete(dir, false)).Try();
        Assert.True(File.Exists(file)).Try();
        TestDir.Remove(dir);
        return default;
    }
#endif

#if !OS_WINDOWS
    [Test]
    static Result RecursiveDeleteRemovesTheWholeTree()
    {
        byte* a = stackalloc byte[TestDir.Capacity];
        byte* b = stackalloc byte[TestDir.Capacity];
        byte* c = stackalloc byte[TestDir.Capacity];
        string dir = TestDir.Fresh(a, "delete-tree").Try();
        string deep = string.Format(new Span<byte>(b, TestDir.Capacity), $"{dir}/x/y/z").Try();
        Directory.CreateDirectory(deep).Try();
        string file = string.Format(new Span<byte>(c, TestDir.Capacity), $"{deep}/f").Try();
        File.WriteAllText(file, "x").Try();
        Assert.False(Directory.Delete(dir, true).IsError).Try();
        Assert.False(Directory.Exists(dir)).Try();
        return default;
    }
#endif

#if !OS_WINDOWS
    [Test]
    static Result DeleteOfASymbolicLinkRemovesTheLinkNotTheTarget()
    {
        byte* a = stackalloc byte[TestDir.Capacity];
        byte* b = stackalloc byte[TestDir.Capacity];
        byte* c = stackalloc byte[TestDir.Capacity];
        string dir = TestDir.Fresh(a, "delete-link").Try();
        string target = TestDir.Child(b, dir, "target").Try();
        Directory.CreateDirectory(target).Try();
        string keep = string.Format(new Span<byte>(c, TestDir.Capacity), $"{target}/keep").Try();
        File.WriteAllText(keep, "x").Try();
        byte* targetPath = stackalloc byte[NativePath.Capacity];
        byte* linkPath = stackalloc byte[NativePath.Capacity];
        byte* d = stackalloc byte[TestDir.Capacity];
        string link = TestDir.Child(d, dir, "link").Try();
        NativePath.Terminate(target, targetPath).Try();
        NativePath.Terminate(link, linkPath).Try();
        Assert.Equal(0, symlink(targetPath, linkPath)).Try();
        Assert.True(Directory.Exists(link)).Try();
        Assert.False(Directory.Delete(link, true).IsError).Try();
        Assert.False(Directory.Exists(link)).Try();
        Assert.True(File.Exists(keep)).Try();
        TestDir.Remove(dir);
        return default;
    }
#endif

    [Test]
    static Result DeleteReportsInvalidNames()
    {
        return Assert.Error(IoError.InvalidName, Directory.Delete("a\0b", true));
    }
}
