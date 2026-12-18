namespace Std;

/// <summary>Access to the environment of the process.</summary>
public static unsafe partial class Environment
{
#if OS_FREESTANDING
    /// <summary>Returns a copy of the value of <c>variable</c> from <c>allocator</c>, or null when it is not set; panics when memory runs out.</summary>
    [AllocationPanic]
    public static string? GetEnvironmentVariable(IAllocator allocator, string variable)
    {
        CompileError("Environment needs a POSIX system"u8);
        return default;
    }
#elif !OS_WINDOWS
    [DllImport("c")]
    private static extern byte* getenv(byte* name);

    /// <summary>Returns a copy of the value of <c>variable</c> from <c>allocator</c>, or null when it is not set; panics when memory runs out.</summary>
    [AllocationPanic]
    public static string? GetEnvironmentVariable(IAllocator allocator, string variable)
    {
        ReadOnlySpan<byte> name = variable;
        if (name.IndexOf((byte)0) >= 0)
        {
            return null;
        }

        byte* terminated = stackalloc byte[name.Length + 1];
        Mem.Copy(name, new Span<byte>(terminated, name.Length));
        terminated[name.Length] = 0;
        byte* value = getenv(terminated);
        if (value == null)
        {
            return null;
        }

        var held = new CString { Pointer = value };
        return Utf8.Trusted(Mem.Dupe<byte>(allocator, held.AsSpan()));
    }
#endif
}

static unsafe class EnvironmentTests
{
    [Test]
    static Result AVariableThatIsSetIsCopied()
    {
        IAllocator allocator = Testing.Allocator();
        string? path = Environment.GetEnvironmentVariable(allocator, "PATH");
        Assert.NotNull(path).Try();
        ReadOnlySpan<byte> bytes = path.Value;
        Assert.True(bytes.Length > 0).Try();
        allocator.Free(path.Value);
        return default;
    }

    [Test]
    static Result AVariableThatIsNotSetIsNull()
    {
        var counting = new FailingAllocator(Testing.Allocator(), 0);
        IAllocator allocator = Interface<IAllocator>.Of(ref counting);
        string? none = Environment.GetEnvironmentVariable(allocator, "CDELTA_STD_TEST_SURELY_UNSET");
        Assert.Null(none).Try();
        string? invalid = Environment.GetEnvironmentVariable(allocator, "A\0B");
        Assert.Null(invalid).Try();
        return Assert.Equal(0, counting.Allocations());
    }

    [Test(Panics = "out of memory")]
    static void AnAllocatorThatRefusesPanics()
    {
        var failing = new FailingAllocator(Testing.Allocator(), 0);
        _ = Environment.GetEnvironmentVariable(Interface<IAllocator>.Of(ref failing), "PATH");
    }
}
