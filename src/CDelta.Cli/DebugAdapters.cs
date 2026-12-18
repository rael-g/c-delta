namespace CDelta.Cli;

internal enum NativeDebugger
{
    Lldb,
    Gdb,
}

internal sealed record NativeAdapter(NativeDebugger Kind, string Executable);

/// <summary>Finds the native debugger's own adapter: <c>lldb-dap</c> or <c>gdb -i dap</c>.</summary>
internal sealed class DebugAdapters(Func<string, string?> find, bool lldbOnly)
{
    public const string LldbName = "lldb";
    public const string GdbName = "gdb";
    private const string LldbExecutable = "lldb-dap";
    private const string GdbExecutable = "gdb";
    private const int OldestVersionedLldb = 14;
    private const int NewestVersionedLldb = 40;

    public static DebugAdapters ForThisSystem(Func<string, string?> find) => new(find, OperatingSystem.IsMacOS() || OperatingSystem.IsWindows());

    /// <summary>The adapter to start, or the message that says what to install.</summary>
    public (NativeAdapter? Adapter, string? Error) Choose(string? requested)
    {
        NativeAdapter? lldb = FindLldb();
        NativeAdapter? gdb = find(GdbExecutable) is { } gdbPath ? new NativeAdapter(NativeDebugger.Gdb, gdbPath) : null;
        switch (requested)
        {
            case LldbName:
                return lldb is null ? (null, "the debugger lldb was requested but no lldb-dap was found on PATH; install LLDB, which ships lldb-dap, in the lldb or llvm package") : (lldb, null);
            case GdbName:
                return gdb is null ? (null, "the debugger gdb was requested but no gdb was found on PATH; install GDB 14 or newer, which has the Debug Adapter Protocol server `gdb -i dap`") : (gdb, null);
            case not null:
                return (null, $"the debugger `{requested}` is unknown; use `{LldbName}` or `{GdbName}`");
        }

        NativeAdapter? chosen = lldb ?? (lldbOnly ? null : gdb);
        if (chosen is not null)
        {
            return (chosen, null);
        }

        return (null, lldbOnly
            ? "no lldb-dap was found on PATH; install LLDB, which ships lldb-dap, in the lldb or llvm package"
            : "no native debugger was found on PATH; install LLDB (lldb-dap, in the lldb or llvm package) or GDB 14 or newer (gdb -i dap)");
    }

    private NativeAdapter? FindLldb()
    {
        if (find(LldbExecutable) is { } plain)
        {
            return new NativeAdapter(NativeDebugger.Lldb, plain);
        }

        for (int version = NewestVersionedLldb; version >= OldestVersionedLldb; version--)
        {
            if (find(LldbExecutable + "-" + version) is { } versioned)
            {
                return new NativeAdapter(NativeDebugger.Lldb, versioned);
            }
        }

        return null;
    }
}
