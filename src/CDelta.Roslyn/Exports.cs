using System.Runtime.InteropServices;

namespace CDelta.Roslyn;

internal static unsafe class Exports
{
    private const string InternalPrefix = "internal: ";
    private const string WholePackageOnly = "only the diagnostics of the whole package are available";

    [UnmanagedCallersOnly(EntryPoint = "cdr_open")]
    public static nint Open(byte* lib, byte* project)
    {
        try
        {
            return GCHandle.ToIntPtr(GCHandle.Alloc(new Session(Text(lib), Text(project))));
        }
        catch (Exception error)
        {
            Console.Error.WriteLine(InternalPrefix + error);
            return 0;
        }
    }

    [UnmanagedCallersOnly(EntryPoint = "cdr_change")]
    public static void Change(nint session, byte* path, byte* text)
    {
        try
        {
            Of(session).Change(Text(path), Text(text));
        }
        catch (Exception error)
        {
            Console.Error.WriteLine(InternalPrefix + error);
        }
    }

    [UnmanagedCallersOnly(EntryPoint = "cdr_diagnostics")]
    public static nint Diagnostics(nint session, byte* path)
    {
        bool whole = path == null;
        return Given(() => whole ? Of(session).Diagnostics : throw new NotSupportedException(WholePackageOnly));
    }

    [UnmanagedCallersOnly(EntryPoint = "cdr_ir")]
    public static nint Ir(nint session) => Given(() => Of(session).Ir);

    [UnmanagedCallersOnly(EntryPoint = "cdr_free")]
    public static void Free(nint text) => Marshal.FreeCoTaskMem(text);

    [UnmanagedCallersOnly(EntryPoint = "cdr_close")]
    public static void Close(nint session) => GCHandle.FromIntPtr(session).Free();

    private static Session Of(nint handle) => (Session)GCHandle.FromIntPtr(handle).Target!;

    private static string Text(byte* value) => Marshal.PtrToStringUTF8((nint)value)!;

    private static nint Given(Func<string> make)
    {
        try
        {
            return Marshal.StringToCoTaskMemUTF8(make());
        }
        catch (Exception error)
        {
            return Marshal.StringToCoTaskMemUTF8(InternalPrefix + error);
        }
    }
}
