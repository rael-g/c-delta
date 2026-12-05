namespace Std;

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

    public static ref int Errno() => ref *ErrnoLocation();

    extension(string value)
    {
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
