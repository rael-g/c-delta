#if OS_WINDOWS
namespace Std;

public static unsafe partial class Environment
{
    /// <summary>Returns a copy of the value of <c>variable</c> from <c>allocator</c>, or null when it is not set; panics when memory runs out.</summary>
    [AllocationPanic]
    public static string? GetEnvironmentVariable(IAllocator allocator, string variable)
    {
        ushort* name = stackalloc ushort[WideText.Capacity];
        if (WideText.Terminate(variable, name).IsError)
        {
            return null;
        }

        ushort* value = stackalloc ushort[WideText.Capacity];
        value[0] = 0;
        uint length = Win32.GetEnvironmentVariableW(name, value, (uint)WideText.Capacity);
        if (length == 0 && Win32.GetLastError() == Win32.VariableNotFound)
        {
            return null;
        }

        if (!WideText.Copy(allocator, value, (int)length).TryGet(out string copy, out _))
        {
            Storage.OutOfMemory();
        }

        return copy;
    }
}
#endif
