namespace Std;

/// <summary>Access to the environment of the process.</summary>
public static unsafe partial class Environment
{
#if OS_FREESTANDING
    /// <summary>Returns a copy of the value of <c>variable</c> from <c>allocator</c>, or null when it is not set.</summary>
    public static Result<string?, AllocError> GetEnvironmentVariable(IAllocator allocator, string variable)
    {
        CompileError("Environment needs a POSIX system"u8);
        return default;
    }
#elif !OS_WINDOWS
    [DllImport("c")]
    private static extern byte* getenv(byte* name);

    /// <summary>Returns a copy of the value of <c>variable</c> from <c>allocator</c>, or null when it is not set.</summary>
    public static Result<string?, AllocError> GetEnvironmentVariable(IAllocator allocator, string variable)
    {
        ReadOnlySpan<byte> name = variable;
        if (name.IndexOf((byte)0) >= 0)
        {
            string? unnamed = null;
            return unnamed;
        }

        byte* terminated = stackalloc byte[name.Length + 1];
        Mem.Copy(name, new Span<byte>(terminated, name.Length));
        terminated[name.Length] = 0;
        byte* value = getenv(terminated);
        if (value == null)
        {
            string? unset = null;
            return unset;
        }

        var held = new CString { Pointer = value };
        if (!Mem.Dupe<byte>(allocator, held.AsSpan()).TryGet(out Span<byte> copy, out AllocError error))
        {
            return error;
        }

        string? found = Utf8.Trusted(copy);
        return found;
    }
#endif
}

static unsafe class EnvironmentTests
{
    [Test]
    static Result AVariableThatIsSetIsCopied()
    {
        byte* storage = stackalloc byte[512];
        var backing = new TestAllocator(storage, 512);
        IAllocator allocator = Interface<IAllocator>.Of(ref backing);
        string? path = Assert.Ok(Environment.GetEnvironmentVariable(allocator, "PATH")).Try();
        Assert.True(path.HasValue).Try();
        ReadOnlySpan<byte> bytes = path.Value;
        Assert.True(bytes.Length > 0).Try();
        Assert.Equal(1, backing.Live).Try();
        allocator.Free(path.Value);
        return default;
    }

    [Test]
    static Result AVariableThatIsNotSetIsNull()
    {
        byte* storage = stackalloc byte[512];
        var backing = new TestAllocator(storage, 512);
        IAllocator allocator = Interface<IAllocator>.Of(ref backing);
        string? none = Assert.Ok(Environment.GetEnvironmentVariable(allocator, "CDELTA_STD_TEST_SURELY_UNSET")).Try();
        Assert.False(none.HasValue).Try();
        string? invalid = Assert.Ok(Environment.GetEnvironmentVariable(allocator, "A\0B")).Try();
        Assert.False(invalid.HasValue).Try();
        return Assert.Equal(0, backing.Allocations);
    }

    [Test]
    static Result AnAllocatorThatRefusesIsReported()
    {
        byte* storage = stackalloc byte[512];
        var backing = new TestAllocator(storage, 512);
        backing.FailAfter = 0;
        IAllocator allocator = Interface<IAllocator>.Of(ref backing);
        return Assert.Error(AllocError.OutOfMemory, Environment.GetEnvironmentVariable(allocator, "PATH"));
    }
}
