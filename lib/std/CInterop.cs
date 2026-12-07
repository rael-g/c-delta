namespace Std;

/// <summary>Helpers for C interop.</summary>
public static unsafe partial class CInterop
{
#if OS_WINDOWS
    [DllImport("c", EntryPoint = "_errno")]
    private static extern int* ErrnoLocation();
#elif OS_MACOS
    [DllImport("c", EntryPoint = "__error")]
    private static extern int* ErrnoLocation();
#else
    [DllImport("c", EntryPoint = "__errno_location")]
    private static extern int* ErrnoLocation();
#endif

    /// <summary>Returns the C <c>errno</c> of the calling thread as a reference, read and written as in C.</summary>
    public static ref int Errno() => ref *ErrnoLocation();

    extension(string value)
    {
        /// <summary>Copies the text and a terminator into memory from <c>allocator</c>; give the result back with <c>CString.Free</c>.</summary>
        public Result<CString, AllocError> ToCString(IAllocator allocator)
        {
            ReadOnlySpan<byte> bytes = value;
            if (!Mem.AllocSpan<byte>(allocator, bytes.Length + 1).TryGet(out Span<byte> copy, out AllocError error))
            {
                return error;
            }

            Mem.Copy(bytes, copy);
            copy[bytes.Length] = 0;
            fixed (byte* start = copy)
            {
                return new CString { Pointer = start };
            }
        }
    }
}

static class CInteropTests
{
    [Test]
    static Result ErrnoIsReadableAndWritableAsInC()
    {
        CInterop.Errno() = 42;
        Assert.Equal(42, CInterop.Errno()).Try();
        CInterop.Errno() = 0;
        return Assert.Equal(0, CInterop.Errno());
    }

#if !OS_WINDOWS
    [Test]
    static Result ErrnoIsSetByAFailingCall()
    {
        CInterop.Errno() = 0;
        Result<File, IoError> missing = File.OpenRead("/tmp/cdelta-stdtest-absent/none");
        Assert.True(missing.IsError).Try();
        return Assert.Equal(2, CInterop.Errno());
    }
#endif
}
