namespace Std;

/// <summary>A new, empty directory under the system's temporary directory, removed with its contents by <c>Dispose</c>; a test that returns without disposing it leaves it behind.</summary>
public unsafe struct TempDir : IDisposable
{
    private const int Capacity = 512;
    private const int Radix = 10;
    private const int MaxAttempts = 64;
    private const byte Separator = (byte)'/';

#if !OS_WINDOWS
    private const string DefaultRoot = "/tmp";

    [DllImport("c")]
    private static extern byte* getenv(byte* name);

    [DllImport("c")]
    private static extern byte* mkdtemp(byte* template);
#else
    private const byte WindowsSeparator = (byte)'\\';
    /// <summary>State of the implementation; not part of the contract.</summary>
    private static uint _counter;
#endif

    /// <summary>State of the implementation; not part of the contract.</summary>
    private byte[] _path = new byte[Capacity];
    /// <summary>State of the implementation; not part of the contract.</summary>
    private int _length;

    /// <summary>State of the implementation; not part of the contract.</summary>
    public TempDir()
    {
    }

    /// <summary>Returns the absolute path of the directory, a view of the buffer of the struct.</summary>
    public string Path()
    {
        fixed (byte* start = _path)
        {
            return Utf8.Trusted(new ReadOnlySpan<byte>(start, _length));
        }
    }

    /// <summary>Makes a new directory with a unique name under <c>TMPDIR</c>, or <c>/tmp</c> without it, on POSIX, and under <c>GetTempPathW</c> on Windows; it allocates nothing.</summary>
    public static Result<TempDir> Create()
    {
        TempDir made = default;
        fixed (byte* path = made._path)
        {
#if !OS_WINDOWS
            ReadOnlySpan<byte> variable = "TMPDIR\0"u8;
            byte* root;
            fixed (byte* name = variable)
            {
                root = getenv(name);
            }

            int length = 0;
            if (root != null)
            {
                while (root[length] != 0)
                {
                    length++;
                }
            }

            ReadOnlySpan<byte> prefix = "/cdelta-XXXXXX\0"u8;
            if (length == 0)
            {
                ReadOnlySpan<byte> fallback = DefaultRoot;
                if (fallback.Length + prefix.Length > Capacity)
                {
                    return Fail(IoError.NameTooLong);
                }

                Mem.Copy(fallback, new Span<byte>(path, Capacity));
                length = fallback.Length;
            }
            else
            {
                while (length > 1 && root[length - 1] == Separator)
                {
                    length--;
                }

                if (length + prefix.Length > Capacity)
                {
                    return Fail(IoError.NameTooLong);
                }

                Mem.Copy(new ReadOnlySpan<byte>(root, length), new Span<byte>(path, Capacity));
            }

            Mem.Copy(prefix, new Span<byte>(path + length, Capacity - length));
            if (mkdtemp(path) == null)
            {
                return Fail(Errno.ToError(CInterop.Errno()));
            }

            made._length = length + prefix.Length - 1;
            return made;
#else
            ushort* units = stackalloc ushort[WideText.Capacity];
            uint count = Win32.GetTempPathW((uint)WideText.Capacity, units);
            if (count == 0 || count >= (uint)WideText.Capacity)
            {
                return Fail(Win32.LastError());
            }

            byte* decoded = stackalloc byte[WideText.Capacity * WideText.BytesPerUnit];
            int length = WideText.Decode(units, (int)count, decoded);
            while (length > 1 && (decoded[length - 1] == WindowsSeparator || decoded[length - 1] == Separator))
            {
                length--;
            }

            ReadOnlySpan<byte> stem = "/cdelta-"u8;
            int room = stem.Length + Radix * 2 + 2;
            if (length + room > Capacity)
            {
                return Fail(IoError.NameTooLong);
            }

            for (int attempt = 0; attempt < MaxAttempts; attempt++)
            {
                Mem.Copy(new ReadOnlySpan<byte>(decoded, length), new Span<byte>(path, Capacity));
                Mem.Copy(stem, new Span<byte>(path + length, Capacity - length));
                int at = length + stem.Length;
                at += Digits(Win32.GetCurrentProcessId(), path + at);
                path[at++] = (byte)'-';
                _counter++;
                at += Digits(Win32.GetTickCount64() + _counter, path + at);
                made._length = at;
                string candidate = made.Path();
                if (Directory.Exists(candidate))
                {
                    continue;
                }

                Directory.CreateDirectory(candidate).Try();
                return made;
            }

            return Fail(IoError.AlreadyExists);
#endif
        }
    }

#if OS_WINDOWS
    private static int Digits(ulong value, byte* destination)
    {
        int count = 0;
        ulong rest = value;
        do
        {
            count++;
            rest /= Radix;
        }
        while (rest != 0);

        rest = value;
        for (int i = count - 1; i >= 0; i--)
        {
            destination[i] = (byte)('0' + (int)(rest % Radix));
            rest /= Radix;
        }

        return count;
    }
#endif

    /// <summary>Removes the directory with everything inside it.</summary>
    public void Dispose()
    {
        if (_length != 0)
        {
            _ = Directory.Delete(Path(), true);
            _length = 0;
        }
    }
}

static unsafe class TempDirTests
{
    [Test]
    static Result CreateMakesAnEmptyAbsoluteDirectory()
    {
        TempDir temp = Assert.Ok(TempDir.Create()).Try();
        string path = temp.Path();
        Assert.True(Path.IsPathRooted(path)).Try();
        Assert.True(Directory.Exists(path)).Try();
        Directory.Enumerator entries = Assert.Ok(Directory.EnumerateFileSystemEntries(path)).Try();
        Assert.Null(entries.Next().Try()).Try();
        entries.Dispose();
        temp.Dispose();
        return Assert.False(Directory.Exists(path));
    }

    [Test]
    static Result EveryDirectoryHasItsOwnName()
    {
        TempDir first = Assert.Ok(TempDir.Create()).Try();
        TempDir second = Assert.Ok(TempDir.Create()).Try();
        Assert.False(Mem.Eql<byte>(first.Path(), second.Path())).Try();
        first.Dispose();
        Assert.True(Directory.Exists(second.Path())).Try();
        second.Dispose();
        return default;
    }

    [Test]
    static Result DisposeRemovesEverythingInside()
    {
        TempDir temp = Assert.Ok(TempDir.Create()).Try();
        string path = temp.Path();
        byte* storage = stackalloc byte[TestPath.Capacity];
        string nested = TestPath.Child(storage, path, "a").Try();
        Directory.CreateDirectory(nested).Try();
        byte* file = stackalloc byte[TestPath.Capacity];
        string inside = TestPath.Child(file, nested, "f").Try();
        File.WriteAllText(inside, "x").Try();
        temp.Dispose();
        Assert.False(File.Exists(inside)).Try();
        Assert.False(Directory.Exists(path)).Try();
        temp.Dispose();
        return default;
    }

    [Test]
    static Result ThePathSurvivesACopy()
    {
        TempDir temp = Assert.Ok(TempDir.Create()).Try();
        TempDir copy = temp;
        Assert.True(Mem.Eql<byte>(temp.Path(), copy.Path())).Try();
        Assert.True(Directory.Exists(copy.Path())).Try();
        temp.Dispose();
        return default;
    }

#if !OS_WINDOWS
    [DllImport("c")]
    private static extern int setenv(byte* name, byte* value, int overwrite);

    [Test]
    static Result TmpdirChoosesTheRootAndATrailingSlashIsDropped()
    {
        TempDir outer = Assert.Ok(TempDir.Create()).Try();
        byte* storage = stackalloc byte[TestPath.Capacity];
        string value = string.Format(new Span<byte>(storage, TestPath.Capacity), $"{outer.Path()}//\0").Try();
        fixed (byte* name = "TMPDIR\0"u8)
        {
            Assert.Equal(0, setenv(name, Raw.Start(value), 1)).Try();
        }

        TempDir inner = Assert.Ok(TempDir.Create()).Try();
        Assert.True(inner.Path().StartsWith(outer.Path())).Try();
        Assert.False(Mem.Eql<byte>(inner.Path(), outer.Path())).Try();
        Assert.False(inner.Path().Contains("//")).Try();
        inner.Dispose();
        outer.Dispose();
        return default;
    }
#endif
}
