namespace Std;

/// <summary>Operations on paths that allocate nothing, except <c>Combine</c>.</summary>
public static class Path
{
    private const int None = -1;
    private const byte Dot = (byte)'.';
    private const byte Slash = (byte)'/';
#if OS_WINDOWS
    private const byte Backslash = (byte)'\\';
    private const byte VolumeSeparator = (byte)':';
    private const int VolumeLength = 2;
    private const byte Preferred = Backslash;
#else
    private const byte Preferred = Slash;
#endif

    /// <summary>Returns the last component of <c>path</c>, as a view of it.</summary>
    public static string GetFileName(string path)
    {
        ReadOnlySpan<byte> bytes = path;
        return Utf8.Trusted(bytes.Slice(NameStart(bytes)));
    }

    /// <summary>Returns the last component of <c>path</c> without its extension, as a view of it.</summary>
    public static string GetFileNameWithoutExtension(string path)
    {
        ReadOnlySpan<byte> bytes = path;
        ReadOnlySpan<byte> name = bytes.Slice(NameStart(bytes));
        int dot = LastDot(name);
        return Utf8.Trusted(dot == None ? name : name.Slice(0, dot));
    }

    /// <summary>Returns the extension of the last component of <c>path</c>, with its dot, as a view of it, or an empty text when there is none.</summary>
    public static string GetExtension(string path)
    {
        ReadOnlySpan<byte> bytes = path;
        ReadOnlySpan<byte> name = bytes.Slice(NameStart(bytes));
        int dot = LastDot(name);
        return dot == None || dot == name.Length - 1 ? "" : Utf8.Trusted(name.Slice(dot));
    }

    /// <summary>Returns the part of <c>path</c> before its last component, as a view of it, or null when there is none.</summary>
    public static string? GetDirectoryName(string path)
    {
        ReadOnlySpan<byte> bytes = path;
        int root = RootLength(bytes);
        if (bytes.Length <= root)
        {
            return null;
        }

        int end = NameStart(bytes);
        while (end > root && IsSeparator(bytes[end - 1]))
        {
            end--;
        }

        return Utf8.Trusted(bytes.Slice(0, end));
    }

    /// <summary>Returns whether <c>path</c> is rooted.</summary>
    public static bool IsPathRooted(string path)
    {
        return RootLength(path) > 0;
    }

    /// <summary>Joins <c>path1</c> and <c>path2</c> with the platform's separator, unless one is already there, into memory from <c>allocator</c>; a rooted <c>path2</c> replaces <c>path1</c>.</summary>
    public static Result<string, AllocError> Combine(IAllocator allocator, string path1, string path2)
    {
        ReadOnlySpan<byte> first = path1;
        ReadOnlySpan<byte> second = path2;
        if (second.Length > 0 && RootLength(second) > 0)
        {
            first = default;
        }

        bool separated = first.Length == 0 || second.Length == 0 || IsSeparator(first[first.Length - 1]);
        int between = separated ? 0 : 1;
        int length = checked(first.Length + between + second.Length);
        if (!Mem.AllocSpan<byte>(allocator, length).TryGet(out Span<byte> joined, out AllocError error))
        {
            return error;
        }

        Mem.Copy(first, joined.Slice(0, first.Length));
        if (!separated)
        {
            joined[first.Length] = Preferred;
        }

        Mem.Copy(second, joined.Slice(first.Length + between));
        return Utf8.Trusted(joined);
    }

    private static bool IsSeparator(byte value)
    {
#if OS_WINDOWS
        return value == Slash || value == Backslash;
#else
        return value == Slash;
#endif
    }

    private static int RootLength(ReadOnlySpan<byte> path)
    {
#if OS_WINDOWS
        if (path.Length >= VolumeLength && path[1] == VolumeSeparator)
        {
            return path.Length > VolumeLength && IsSeparator(path[VolumeLength]) ? VolumeLength + 1 : VolumeLength;
        }
#endif
        return path.Length > 0 && IsSeparator(path[0]) ? 1 : 0;
    }

    private static int NameStart(ReadOnlySpan<byte> path)
    {
        int start = path.Length;
        int root = RootLength(path);
        while (start > root && !IsSeparator(path[start - 1]))
        {
            start--;
        }

        return start;
    }

    private static int LastDot(ReadOnlySpan<byte> name)
    {
        for (int i = name.Length - 1; i >= 0; i--)
        {
            if (name[i] == Dot)
            {
                return i;
            }
        }

        return None;
    }
}

static unsafe class PathTests
{
    [Test]
    static Result GetFileNameTakesTheLastComponent()
    {
        Assert.Equal("c.txt", Path.GetFileName("/a/b/c.txt")).Try();
        Assert.Equal("c.txt", Path.GetFileName("c.txt")).Try();
        Assert.Equal("", Path.GetFileName("/a/b/")).Try();
        Assert.Equal("", Path.GetFileName("/")).Try();
        Assert.Equal("", Path.GetFileName("")).Try();
        return Assert.Equal("b", Path.GetFileName("a/b"));
    }

    [Test]
    static Result GetFileNameWithoutExtensionDropsTheLastExtension()
    {
        Assert.Equal("c", Path.GetFileNameWithoutExtension("/a/b/c.txt")).Try();
        Assert.Equal("c.tar", Path.GetFileNameWithoutExtension("c.tar.gz")).Try();
        Assert.Equal("noext", Path.GetFileNameWithoutExtension("/a/noext")).Try();
        Assert.Equal("", Path.GetFileNameWithoutExtension(".hidden")).Try();
        Assert.Equal("c", Path.GetFileNameWithoutExtension("c.")).Try();
        Assert.Equal("c", Path.GetFileNameWithoutExtension("/a.b/c")).Try();
        return Assert.Equal("", Path.GetFileNameWithoutExtension("/a/b/"));
    }

    [Test]
    static Result GetExtensionIncludesTheDot()
    {
        Assert.Equal(".txt", Path.GetExtension("/a/b/c.txt")).Try();
        Assert.Equal(".gz", Path.GetExtension("c.tar.gz")).Try();
        Assert.Equal("", Path.GetExtension("noext")).Try();
        Assert.Equal("", Path.GetExtension("c.")).Try();
        Assert.Equal(".hidden", Path.GetExtension(".hidden")).Try();
        Assert.Equal("", Path.GetExtension("/a.b/c")).Try();
        return Assert.Equal("", Path.GetExtension(""));
    }

    [Test]
    static Result GetDirectoryNameDropsTheLastComponent()
    {
        Assert.Equal("/a/b", Path.GetDirectoryName("/a/b/c.txt").Value).Try();
        Assert.Equal("/a", Path.GetDirectoryName("/a/b").Value).Try();
        Assert.Equal("/a/b", Path.GetDirectoryName("/a/b/").Value).Try();
        Assert.Equal("a", Path.GetDirectoryName("a/b").Value).Try();
        Assert.Equal("", Path.GetDirectoryName("file").Value).Try();
        Assert.Equal("/", Path.GetDirectoryName("/a").Value).Try();
        Assert.Null(Path.GetDirectoryName("/")).Try();
        return Assert.Null(Path.GetDirectoryName(""));
    }

    [Test]
    static Result IsPathRootedLooksAtTheFirstCharacter()
    {
        Assert.True(Path.IsPathRooted("/a")).Try();
        Assert.True(Path.IsPathRooted("/")).Try();
        Assert.False(Path.IsPathRooted("a/b")).Try();
        Assert.False(Path.IsPathRooted("")).Try();
        return Assert.False(Path.IsPathRooted("./a"));
    }

    [Test]
    static Result CombineJoinsWithOneSeparatorAndLetsARootedSecondPathWin()
    {
        IAllocator allocator = Testing.Allocator();
#if OS_WINDOWS
        TestOwned.Equal(allocator, "a\\b", Path.Combine(allocator, "a", "b")).Try();
#else
        TestOwned.Equal(allocator, "a/b", Path.Combine(allocator, "a", "b")).Try();
#endif
        TestOwned.Equal(allocator, "a/b", Path.Combine(allocator, "a/", "b")).Try();
        TestOwned.Equal(allocator, "/b", Path.Combine(allocator, "a", "/b")).Try();
        TestOwned.Equal(allocator, "b", Path.Combine(allocator, "", "b")).Try();
        TestOwned.Equal(allocator, "a", Path.Combine(allocator, "a", "")).Try();
        TestOwned.Equal(allocator, "", Path.Combine(allocator, "", "")).Try();
#if OS_WINDOWS
        return TestOwned.Equal(allocator, "/x\\y/z", Path.Combine(allocator, "/x", "y/z"));
#else
        return TestOwned.Equal(allocator, "/x/y/z", Path.Combine(allocator, "/x", "y/z"));
#endif
    }

    [Test]
    static Result CombineReportsOutOfMemory()
    {
        var failing = new FailingAllocator(Testing.Allocator(), 0);
        IAllocator allocator = Interface<IAllocator>.Of(ref failing);
        return Assert.Error(AllocError.OutOfMemory, Path.Combine(allocator, "abc", "def"));
    }

    private static Result CombineAndFree(IAllocator allocator)
    {
        if (!Path.Combine(allocator, "abc", "def").TryGet(out string joined, out AllocError error))
        {
            return Fail(error);
        }

        allocator.Free(joined);
        if (!Path.Combine(allocator, "abc", "/def").TryGet(out string rooted, out error))
        {
            return Fail(error);
        }

        allocator.Free(rooted);
        return default;
    }

    [Test]
    static Result CombineSurvivesEveryAllocationFailure() => Testing.CheckAllocationFailures(CombineAndFree);
}
