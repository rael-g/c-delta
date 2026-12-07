using System;

namespace Std;

public unsafe partial struct Process : IDisposable
{
    /// <summary>The pipe to the child's standard input when redirected, otherwise the default file.</summary>
    public File StandardInput;
    /// <summary>The pipe from the child's standard output when redirected, otherwise the default file.</summary>
    public File StandardOutput;
    /// <summary>The pipe from the child's standard error when redirected, otherwise the default file.</summary>
    public File StandardError;
    /// <summary>State of the implementation; not part of the contract.</summary>
    public int _id;
    /// <summary>State of the implementation; not part of the contract.</summary>
    public int _exitCode;
    /// <summary>State of the implementation; not part of the contract.</summary>
    public byte _state;
    /// <summary>State of the implementation; not part of the contract.</summary>
    public nint _handle;

    private const byte Running = 1;
    private const byte Exited = 2;

#if OS_FREESTANDING || OS_WASI
    /// <summary>Starts the program of <c>startInfo</c> with <c>arguments</c>, searching <c>PATH</c> when the name has no separator; <c>allocator</c> is used only during the call.</summary>
    public static Result<Process, IoError> Start(IAllocator allocator, in ProcessStartInfo startInfo, ReadOnlySpan<string> arguments)
    {
        CompileError("Process.Start needs a POSIX system"u8);
        return default;
    }

    /// <summary>Waits until the child ends.</summary>
    public Result<Void, IoError> WaitForExit()
    {
        CompileError("Process.Start needs a POSIX system"u8);
        return default;
    }

    /// <summary>Ends the child by force.</summary>
    public Result<Void, IoError> Kill()
    {
        CompileError("Process.Start needs a POSIX system"u8);
        return default;
    }

    /// <summary>Closes the pipes and the handle without waiting for the child.</summary>
    public void Dispose()
    {
        CompileError("Process.Start needs a POSIX system"u8);
    }
#elif !OS_WINDOWS
    private const int StandardStreams = 3;
    private const int PipeEnds = 2;
    private const int ReadEnd = 0;
    private const int WriteEnd = 1;
    private const int Unused = -1;
    private const int DuplicateAbove = 0;
    private const int SetDescriptorFlags = 2;
    private const int CloseOnExec = 1;
    private const int BrokenPipeSignal = 13;
    private const int KillSignal = 9;
    private const int SignalMask = 0x7F;
    private const int ExitShift = 8;
    private const int ExitMask = 0xFF;
    private const int SignalledBase = 128;
    private const int CannotExecute = 127;
    private const int ArgvExtra = 2;

    [DllImport("c")]
    private static extern int fork();

    [DllImport("c")]
    private static extern int execvp(byte* file, byte** arguments);

    [DllImport("c")]
    private static extern void _exit(int code);

    [DllImport("c")]
    private static extern int pipe(int* ends);

    [DllImport("c")]
    private static extern int dup2(int descriptor, int target);

    [DllImport("c")]
    private static extern int fcntl(int descriptor, int command, __arglist);

    [DllImport("c")]
    private static extern int chdir(byte* path);

    [DllImport("c")]
    private static extern nint signal(int number, nint handler);

    [DllImport("c")]
    private static extern int kill(int process, int number);

    [DllImport("c")]
    private static extern int waitpid(int process, int* status, int options);

    [DllImport("c")]
    private static extern nint read(int descriptor, byte* bytes, nuint count);

    [DllImport("c")]
    private static extern nint write(int descriptor, byte* bytes, nuint count);

    [DllImport("c")]
    private static extern int close(int descriptor);

    /// <summary>Starts the program of <c>startInfo</c> with <c>arguments</c>, searching <c>PATH</c> when the name has no separator; <c>allocator</c> is used only during the call.</summary>
    public static Result<Process, IoError> Start(IAllocator allocator, in ProcessStartInfo startInfo, ReadOnlySpan<string> arguments)
    {
        nuint table = (nuint)(arguments.Length + ArgvExtra) * (nuint)sizeof(nint);
        nuint size = table + Terminated(startInfo.FileName).Try();
        for (int i = 0; i < arguments.Length; i++)
        {
            size += Terminated(arguments[i]).Try();
        }

        if (startInfo.WorkingDirectory is { } directory)
        {
            size += Terminated(directory).Try();
        }

        if (!allocator.Alloc(size, (nuint)sizeof(nint)).TryGet(out Span<byte> memory, out _))
        {
            return IoError.OutOfMemory;
        }

        Defer(() => allocator.Free(memory));
        fixed (byte* start = memory)
        {
            byte** argv = (byte**)start;
            byte* text = start + table;
            byte* file = Place(ref text, startInfo.FileName);
            argv[0] = file;
            for (int i = 0; i < arguments.Length; i++)
            {
                argv[i + 1] = Place(ref text, arguments[i]);
            }

            argv[arguments.Length + 1] = null;
            byte* working = null;
            if (startInfo.WorkingDirectory is { } wanted)
            {
                working = Place(ref text, wanted);
            }

            return Spawn(file, argv, working, startInfo.RedirectStandardInput, startInfo.RedirectStandardOutput, startInfo.RedirectStandardError);
        }
    }

    /// <summary>Waits until the child ends.</summary>
    public Result<Void, IoError> WaitForExit()
    {
        RequireStarted();
        if (_state == Exited)
        {
            return default;
        }

        int status = 0;
        while (waitpid(_id, &status, 0) < 0)
        {
            int code = CInterop.Errno();
            if (code != Errno.Interrupted)
            {
                return Errno.ToError(code);
            }
        }

        int number = status & SignalMask;
        _exitCode = number == 0 ? (status >> ExitShift) & ExitMask : SignalledBase + number;
        _state = Exited;
        return default;
    }

    /// <summary>Ends the child by force.</summary>
    public Result<Void, IoError> Kill()
    {
        RequireStarted();
        if (_state == Running && kill(_id, KillSignal) != 0)
        {
            return Errno.ToError(CInterop.Errno());
        }

        return default;
    }

    /// <summary>Closes the pipes and the handle without waiting for the child.</summary>
    public void Dispose()
    {
        Release(ref StandardInput);
        Release(ref StandardOutput);
        Release(ref StandardError);
    }

    private static void Release(ref File stream)
    {
        if (stream.Handle > 0)
        {
            _ = close((int)stream.Handle);
            stream = default;
        }
    }

    private static Result<nuint, IoError> Terminated(string value)
    {
        ReadOnlySpan<byte> bytes = value;
        if (bytes.IndexOf((byte)0) >= 0)
        {
            return IoError.InvalidName;
        }

        return (nuint)bytes.Length + 1;
    }

    private static byte* Place(ref byte* next, string value)
    {
        ReadOnlySpan<byte> bytes = value;
        byte* placed = next;
        Mem.Copy(bytes, new Span<byte>(placed, bytes.Length));
        placed[bytes.Length] = 0;
        next = placed + bytes.Length + 1;
        return placed;
    }

    private static Result<Process, IoError> Spawn(byte* file, byte** argv, byte* working, bool input, bool output, bool error)
    {
        int* ends = stackalloc int[(StandardStreams + 1) * PipeEnds];
        for (int i = 0; i < (StandardStreams + 1) * PipeEnds; i++)
        {
            ends[i] = Unused;
        }

        bool* wanted = stackalloc bool[StandardStreams + 1];
        wanted[0] = input;
        wanted[1] = output;
        wanted[2] = error;
        wanted[StandardStreams] = true;
        for (int stream = 0; stream <= StandardStreams; stream++)
        {
            if (wanted[stream] && !Open(ends + stream * PipeEnds))
            {
                int code = CInterop.Errno();
                CloseAll(ends);
                return Errno.ToError(code);
            }
        }

        int* report = ends + StandardStreams * PipeEnds;
        int child = fork();
        if (child == 0)
        {
            Become(file, argv, working, ends);
        }

        if (child < 0)
        {
            int code = CInterop.Errno();
            CloseAll(ends);
            if (code == Errno.TryAgain)
            {
                return IoError.SystemResources;
            }

            return Errno.ToError(code);
        }

        _ = close(report[WriteEnd]);
        report[WriteEnd] = Unused;
        int failure = 0;
        nint received = read(report[ReadEnd], (byte*)&failure, (nuint)sizeof(int));
        while (received < 0 && CInterop.Errno() == Errno.Interrupted)
        {
            received = read(report[ReadEnd], (byte*)&failure, (nuint)sizeof(int));
        }

        if (received > 0)
        {
            int status = 0;
            _ = waitpid(child, &status, 0);
            CloseAll(ends);
            return Errno.ToError(failure);
        }

        Process process = default;
        process._id = child;
        process._state = Running;
        if (input) process.StandardInput = Keep(ends, 0, WriteEnd);
        if (output) process.StandardOutput = Keep(ends, 1, ReadEnd);
        if (error) process.StandardError = Keep(ends, 2, ReadEnd);
        CloseAll(ends);
        return process;
    }

    private static bool Open(int* ends)
    {
        if (pipe(ends) != 0)
        {
            return false;
        }

        return Reserve(ref ends[ReadEnd]) && Reserve(ref ends[WriteEnd]);
    }

    private static bool Reserve(ref int descriptor)
    {
        if (descriptor < StandardStreams)
        {
            int moved = fcntl(descriptor, DuplicateAbove, __arglist(StandardStreams));
            if (moved < 0)
            {
                return false;
            }

            _ = close(descriptor);
            descriptor = moved;
        }

        return fcntl(descriptor, SetDescriptorFlags, __arglist(CloseOnExec)) == 0;
    }

    private static File Keep(int* ends, int stream, int end)
    {
        int slot = stream * PipeEnds + end;
        var kept = new File { Handle = ends[slot] };
        ends[slot] = Unused;
        return kept;
    }

    private static void CloseAll(int* ends)
    {
        for (int i = 0; i < (StandardStreams + 1) * PipeEnds; i++)
        {
            if (ends[i] != Unused)
            {
                _ = close(ends[i]);
                ends[i] = Unused;
            }
        }
    }

    private static void Become(byte* file, byte** argv, byte* working, int* ends)
    {
        bool ready = true;
        for (int stream = 0; stream < StandardStreams; stream++)
        {
            int descriptor = ends[stream * PipeEnds + (stream == 0 ? ReadEnd : WriteEnd)];
            if (ready && descriptor != Unused)
            {
                ready = dup2(descriptor, stream) >= 0;
            }
        }

        if (ready && (working == null || chdir(working) == 0))
        {
            _ = signal(BrokenPipeSignal, 0);
            _ = execvp(file, argv);
        }

        int failure = CInterop.Errno();
        _ = write(ends[StandardStreams * PipeEnds + WriteEnd], (byte*)&failure, (nuint)sizeof(int));
        _exit(CannotExecute);
    }
#endif

    /// <summary>Returns the identifier of the child.</summary>
    public int Id()
    {
        RequireStarted();
        return _id;
    }

    /// <summary>Returns the exit code of the child, 128 plus the signal when a signal ended it; calling it before <c>WaitForExit</c> has succeeded is illegal behavior.</summary>
    public int ExitCode()
    {
        if (_state != Exited)
        {
            Defect.Illegal("the exit code of a process that WaitForExit has not seen end"u8);
        }

        return _exitCode;
    }

    private void RequireStarted()
    {
        if (_state == 0)
        {
            Defect.Illegal("the process was not started"u8);
        }
    }

}

static unsafe class ProcessChildTests
{
    private const int Room = 8192;
    private const int TextRoom = 64;
#if OS_WINDOWS
    private const string ShellFile = "cmd";
    private const string ShellFlag = "/c";
    private const string Wait = "ping -n 30 127.0.0.1 >nul";
    private const int KillExitCode = -1;
#else
    private const string ShellFile = "/bin/sh";
    private const string ShellFlag = "-c";
    private const string Wait = "sleep 30";
    private const int KillExitCode = 137;
#endif

    private static Result<Process, IoError> Shell(IAllocator allocator, string script, bool input, bool output, bool error, string? directory)
    {
        var info = new ProcessStartInfo { FileName = ShellFile, WorkingDirectory = directory, RedirectStandardInput = input, RedirectStandardOutput = output, RedirectStandardError = error };
        return Process.Start(allocator, info, [ShellFlag, script]);
    }

    private static Result Drain(File stream, byte* storage, int capacity, out int length)
    {
        length = 0;
        while (length < capacity)
        {
            int count = stream.Read(new Span<byte>(storage + length, capacity - length)).Try();
            if (count == 0)
            {
                break;
            }

            length += count;
        }

        return default;
    }

    private static bool SameText(byte* text, int length, string expected)
    {
        ReadOnlySpan<byte> wanted = expected;
        int at = 0;
        for (int i = 0; i < length; i++)
        {
            if (text[i] == (byte)'\r' || text[i] == (byte)' ')
            {
                continue;
            }

            while (at < wanted.Length && wanted[at] == (byte)' ')
            {
                at++;
            }

            if (at >= wanted.Length || wanted[at] != text[i])
            {
                return false;
            }

            at++;
        }

        while (at < wanted.Length && (wanted[at] == (byte)' ' || wanted[at] == (byte)'\n'))
        {
            at++;
        }

        return at == wanted.Length;
    }

    [Test]
    static Result AChildReportsItsExitCode()
    {
        byte* storage = stackalloc byte[Room];
        var backing = new TestAllocator(storage, Room);
        IAllocator allocator = Interface<IAllocator>.Of(ref backing);
        Process child = Assert.Ok(Shell(allocator, "exit 3", false, false, false, null)).Try();
        Assert.True(child.Id() > 0).Try();
        Assert.Ok(child.WaitForExit()).Try();
        Assert.Equal(3, child.ExitCode()).Try();
        Assert.Ok(child.WaitForExit()).Try();
        Assert.Equal(0, backing.Live).Try();
        child.Dispose();
        return default;
    }

    [Test]
    static Result RedirectedOutputAndErrorArePipes()
    {
        byte* storage = stackalloc byte[Room];
        var backing = new TestAllocator(storage, Room);
        IAllocator allocator = Interface<IAllocator>.Of(ref backing);
#if OS_WINDOWS
        string script = "echo out& echo err 1>&2";
#else
        string script = "echo out; echo err 1>&2";
#endif
        Process child = Assert.Ok(Shell(allocator, script, false, true, true, null)).Try();
        byte* text = stackalloc byte[TextRoom];
        Drain(child.StandardOutput, text, TextRoom, out int length).Try();
        Assert.True(SameText(text, length, "out\n")).Try();
        Drain(child.StandardError, text, TextRoom, out length).Try();
        Assert.True(SameText(text, length, "err\n")).Try();
        Assert.Ok(child.WaitForExit()).Try();
        Assert.Equal(0, child.ExitCode()).Try();
        child.Dispose();
        return default;
    }

    [Test]
    static Result RedirectedInputFeedsTheChild()
    {
        byte* storage = stackalloc byte[Room];
        var backing = new TestAllocator(storage, Room);
        IAllocator allocator = Interface<IAllocator>.Of(ref backing);
#if OS_WINDOWS
        string script = "more";
#else
        string script = "cat";
#endif
        Process child = Assert.Ok(Shell(allocator, script, true, true, false, null)).Try();
        Assert.Ok(child.StandardInput.Write("round trip"u8)).Try();
        child.StandardInput.Dispose();
        child.StandardInput = default;
        byte* text = stackalloc byte[TextRoom];
        Drain(child.StandardOutput, text, TextRoom, out int length).Try();
#if OS_WINDOWS
        Assert.True(SameText(text, length, "roundtrip\n")).Try();
#else
        Assert.True(SameText(text, length, "roundtrip")).Try();
#endif
        Assert.Ok(child.WaitForExit()).Try();
        child.Dispose();
        return default;
    }

    [Test]
    static Result AStreamThatIsNotRedirectedIsTheDefaultFile()
    {
        byte* storage = stackalloc byte[Room];
        var backing = new TestAllocator(storage, Room);
        IAllocator allocator = Interface<IAllocator>.Of(ref backing);
        Process child = Assert.Ok(Shell(allocator, "exit 0", false, false, false, null)).Try();
        Assert.Equal(0, (int)child.StandardInput.Handle).Try();
        Assert.Equal(0, (int)child.StandardOutput.Handle).Try();
        Assert.Equal(0, (int)child.StandardError.Handle).Try();
        child.WaitForExit().Try();
        child.Dispose();
        return default;
    }

    [Test]
    static Result TheWorkingDirectoryOfTheChildCanBeSet()
    {
        byte* storage = stackalloc byte[Room];
        var backing = new TestAllocator(storage, Room);
        IAllocator allocator = Interface<IAllocator>.Of(ref backing);
        TempDir temp = Assert.Ok(TempDir.Create()).Try();
        string leaf = Path.GetFileName(temp.Path());
#if OS_WINDOWS
        string script = "cd";
#else
        string script = "pwd";
#endif
        Process child = Assert.Ok(Shell(allocator, script, false, true, false, temp.Path())).Try();
        byte* text = stackalloc byte[TestPath.Capacity];
        Drain(child.StandardOutput, text, TestPath.Capacity, out int length).Try();
        ReadOnlySpan<byte> printed = new ReadOnlySpan<byte>(text, length);
        Assert.True(printed.IndexOf((ReadOnlySpan<byte>)leaf) >= 0).Try();
        child.WaitForExit().Try();
        child.Dispose();
        temp.Dispose();
        return default;
    }

    [Test]
    static Result ArgumentsArePassedAsSeparateArguments()
    {
        byte* storage = stackalloc byte[Room];
        var backing = new TestAllocator(storage, Room);
        IAllocator allocator = Interface<IAllocator>.Of(ref backing);
        var info = new ProcessStartInfo { FileName = ShellFile, RedirectStandardOutput = true };
#if OS_WINDOWS
        Process child = Assert.Ok(Process.Start(allocator, info, [ShellFlag, "echo", "first arg", "second"])).Try();
        string expected = "\"firstarg\"second\n";
#else
        Process child = Assert.Ok(Process.Start(allocator, info, [ShellFlag, "printf '%s|%s' \"$0\" \"$1\"", "first arg", "second"])).Try();
        string expected = "firstarg|second";
#endif
        byte* text = stackalloc byte[TextRoom];
        Drain(child.StandardOutput, text, TextRoom, out int length).Try();
        Assert.True(SameText(text, length, expected)).Try();
        child.WaitForExit().Try();
        child.Dispose();
        return default;
    }

    [Test]
    static Result TheFileNameIsSearchedInThePath()
    {
        byte* storage = stackalloc byte[Room];
        var backing = new TestAllocator(storage, Room);
        IAllocator allocator = Interface<IAllocator>.Of(ref backing);
#if OS_WINDOWS
        var info = new ProcessStartInfo { FileName = "cmd" };
        Process child = Assert.Ok(Process.Start(allocator, info, ["/c", "exit 4"])).Try();
#else
        var info = new ProcessStartInfo { FileName = "sh" };
        Process child = Assert.Ok(Process.Start(allocator, info, ["-c", "exit 4"])).Try();
#endif
        child.WaitForExit().Try();
        Assert.Equal(4, child.ExitCode()).Try();
        child.Dispose();
        return default;
    }

    [Test]
    static Result StartingAMissingProgramFails()
    {
        byte* storage = stackalloc byte[Room];
        var backing = new TestAllocator(storage, Room);
        IAllocator allocator = Interface<IAllocator>.Of(ref backing);
        var info = new ProcessStartInfo { FileName = "cdelta-no-such-program" };
        Assert.Error(IoError.NotFound, Process.Start(allocator, info, default(ReadOnlySpan<string>))).Try();
        return Assert.Equal(0, backing.Live);
    }

    [Test]
    static Result StartReportsInvalidNamesAndOutOfMemory()
    {
        byte* storage = stackalloc byte[Room];
        var backing = new TestAllocator(storage, Room);
        IAllocator allocator = Interface<IAllocator>.Of(ref backing);
        var bad = new ProcessStartInfo { FileName = "a\0b" };
        Assert.Error(IoError.InvalidName, Process.Start(allocator, bad, default(ReadOnlySpan<string>))).Try();
        backing.FailAfter = 0;
        var info = new ProcessStartInfo { FileName = ShellFile };
        return Assert.Error(IoError.OutOfMemory, Process.Start(allocator, info, [ShellFlag, "exit 0"]));
    }

    [Test]
    static Result KillEndsTheChildWithTheSignalExitCode()
    {
        byte* storage = stackalloc byte[Room];
        var backing = new TestAllocator(storage, Room);
        IAllocator allocator = Interface<IAllocator>.Of(ref backing);
        Process child = Assert.Ok(Shell(allocator, Wait, false, false, false, null)).Try();
        Assert.Ok(child.Kill()).Try();
        Assert.Ok(child.WaitForExit()).Try();
        Assert.Equal(KillExitCode, child.ExitCode()).Try();
        Assert.Ok(child.Kill()).Try();
        child.Dispose();
        return default;
    }

    [Test]
    static Result DisposeClosesThePipesWithoutWaiting()
    {
        byte* storage = stackalloc byte[Room];
        var backing = new TestAllocator(storage, Room);
        IAllocator allocator = Interface<IAllocator>.Of(ref backing);
        Process child = Assert.Ok(Shell(allocator, Wait, true, true, true, null)).Try();
        Assert.True(child.StandardInput.Handle > 0).Try();
        child.Dispose();
        Assert.Equal(0, (int)child.StandardInput.Handle).Try();
#if !OS_WINDOWS
        Assert.Ok(child.Kill()).Try();
        child.WaitForExit().Try();
#endif
        return default;
    }

    [Test(Panics = "WaitForExit has not seen end")]
    static void ExitCodeBeforeWaitForExitPanics()
    {
        Process child = default;
        _ = child.ExitCode();
    }
}
