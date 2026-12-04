namespace Std;

internal static unsafe class NativePath
{
#if OS_MACOS || OS_FREEBSD
    public const int Capacity = 1024;
#else
    public const int Capacity = 4096;
#endif

    public static Result<Void, IoError> Terminate(string path, byte* buffer)
    {
        ReadOnlySpan<byte> bytes = path;
        if (bytes.IndexOf((byte)0) >= 0)
        {
            return IoError.InvalidName;
        }

        if (bytes.Length >= Capacity)
        {
            return IoError.NameTooLong;
        }

        Mem.Copy(bytes, new Span<byte>(buffer, bytes.Length));
        buffer[bytes.Length] = 0;
        return default;
    }
}
