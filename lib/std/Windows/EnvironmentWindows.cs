#if OS_WINDOWS
namespace Std;

public static unsafe partial class Environment
{
    /// <summary>Returns a copy of the value of <c>variable</c> from <c>allocator</c>, or null when it is not set.</summary>
    public static Result<string?, AllocError> GetEnvironmentVariable(IAllocator allocator, string variable)
    {
        ushort* name = stackalloc ushort[WideText.Capacity];
        string? absent = null;
        if (WideText.Terminate(variable, name).IsError)
        {
            return absent;
        }

        ushort* value = stackalloc ushort[WideText.Capacity];
        value[0] = 0;
        uint length = Win32.GetEnvironmentVariableW(name, value, (uint)WideText.Capacity);
        if (length == 0 && Win32.GetLastError() == Win32.VariableNotFound)
        {
            return absent;
        }

        if (!WideText.Copy(allocator, value, (int)length).TryGet(out string copy, out AllocError error))
        {
            return error;
        }

        string? found = copy;
        return found;
    }
}
#endif
