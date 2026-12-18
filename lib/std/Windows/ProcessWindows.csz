#if OS_WINDOWS
namespace Std;

public unsafe partial struct Process
{
    private const int StandardStreams = 3;
    private const int PipeEnds = 2;
    private const int ReadEnd = 0;
    private const int WriteEnd = 1;
    private const int SecurityWords = 3;
    private const int SecurityInheritWord = 2;
    private const int StartupWords = 13;
    private const int StartupSize = 104;
    private const int FlagsHalfWord = 15;
    private const int FirstHandleWord = 10;
    private const int InformationWords = 3;
    private const int ProcessWord = 0;
    private const int ThreadWord = 1;
    private const int IdentifierWord = 2;
    private const uint KilledCode = 0xFFFFFFFF;
    private const ushort Quote = '"';
    private const ushort Backslash = '\\';
    private const ushort Space = ' ';
    private const ushort Tab = '\t';

    /// <summary>Starts the program of <c>startInfo</c> with <c>arguments</c>, searching <c>PATH</c> when the name has no separator; <c>allocator</c> is used only during the call.</summary>
    public static Result<Process, IoError> Start(IAllocator allocator, in ProcessStartInfo startInfo, ReadOnlySpan<string> arguments)
    {
        ReadOnlySpan<byte> file = startInfo.FileName;
        int capacity = Quoted(file.Length);
        for (int i = 0; i < arguments.Length; i++)
        {
            ReadOnlySpan<byte> argument = arguments[i];
            capacity += Quoted(argument.Length);
        }

        if (capacity > WideText.Capacity)
        {
            return IoError.NameTooLong;
        }

        if (!Mem.TryAllocSpan<ushort>(allocator, capacity).TryGet(out Span<ushort> memory, out _))
        {
            return IoError.OutOfMemory;
        }

        Defer(() => Mem.FreeSpan<ushort>(allocator, memory));
        ushort* scratch = stackalloc ushort[WideText.Capacity];
        ushort* directory = null;
        ushort* working = stackalloc ushort[WideText.Capacity];
        if (startInfo.WorkingDirectory is { } wanted)
        {
            _ = WideText.Terminate(wanted, working).Try();
            directory = working;
        }

        fixed (ushort* line = memory)
        {
            int length = 0;
            Append(line, ref length, scratch, WideText.Terminate(startInfo.FileName, scratch).Try());
            for (int i = 0; i < arguments.Length; i++)
            {
                line[length++] = Space;
                Append(line, ref length, scratch, WideText.Terminate(arguments[i], scratch).Try());
            }

            line[length] = 0;
            return Spawn(line, directory, startInfo.RedirectStandardInput, startInfo.RedirectStandardOutput, startInfo.RedirectStandardError);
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

        uint code = 0;
        if (Win32.WaitForSingleObject(_handle, Win32.Forever) != 0 || Win32.GetExitCodeProcess(_handle, &code) == 0)
        {
            return Win32.LastError();
        }

        _exitCode = unchecked((int)code);
        _state = Exited;
        return default;
    }

    /// <summary>Ends the child by force.</summary>
    public Result<Void, IoError> Kill()
    {
        RequireStarted();
        if (_state == Running && Win32.TerminateProcess(_handle, KilledCode) == 0)
        {
            uint code = Win32.GetLastError();
            if (Win32.WaitForSingleObject(_handle, 0) != 0)
            {
                return Win32.Error(code);
            }
        }

        return default;
    }

    /// <summary>Closes the pipes and the handle without waiting for the child.</summary>
    public void Dispose()
    {
        Release(ref StandardInput);
        Release(ref StandardOutput);
        Release(ref StandardError);
        if (_handle != 0)
        {
            _ = Win32.CloseHandle(_handle);
            _handle = 0;
        }
    }

    private static void Release(ref File stream)
    {
        if (stream.Handle != 0)
        {
            _ = Win32.CloseHandle(stream.Handle);
            stream = default;
        }
    }

    private static int Quoted(int length) => length * PipeEnds + StandardStreams;

    private static void Append(ushort* line, ref int length, ushort* argument, int count)
    {
        bool plain = count > 0;
        for (int i = 0; i < count; i++)
        {
            if (argument[i] == Space || argument[i] == Tab || argument[i] == Quote)
            {
                plain = false;
            }
        }

        if (plain)
        {
            for (int i = 0; i < count; i++)
            {
                line[length++] = argument[i];
            }

            return;
        }

        line[length++] = Quote;
        int slashes = 0;
        for (int i = 0; i < count; i++)
        {
            if (argument[i] == Quote)
            {
                for (int j = 0; j <= slashes; j++)
                {
                    line[length++] = Backslash;
                }
            }

            slashes = argument[i] == Backslash ? slashes + 1 : 0;
            line[length++] = argument[i];
        }

        for (int j = 0; j < slashes; j++)
        {
            line[length++] = Backslash;
        }

        line[length++] = Quote;
    }

    private static Result<Process, IoError> Spawn(ushort* line, ushort* directory, bool input, bool output, bool error)
    {
        nint* ends = stackalloc nint[StandardStreams * PipeEnds];
        for (int i = 0; i < StandardStreams * PipeEnds; i++)
        {
            ends[i] = 0;
        }

        bool* wanted = stackalloc bool[StandardStreams];
        wanted[0] = input;
        wanted[1] = output;
        wanted[2] = error;
        nint* security = stackalloc nint[SecurityWords];
        security[0] = SecurityWords * sizeof(nint);
        security[1] = 0;
        security[SecurityInheritWord] = 1;
        nint* startup = stackalloc nint[StartupWords];
        for (int i = 0; i < StartupWords; i++)
        {
            startup[i] = 0;
        }

        *(uint*)startup = StartupSize;
        ((uint*)startup)[FlagsHalfWord] = Win32.UseStandardHandles;
        for (int stream = 0; stream < StandardStreams; stream++)
        {
            nint* pair = ends + stream * PipeEnds;
            int child = stream == 0 ? ReadEnd : WriteEnd;
            if (!wanted[stream])
            {
                startup[FirstHandleWord + stream] = Win32.GetStdHandle(Win32.FirstStandardHandle - (uint)stream);
                continue;
            }

            if (Win32.CreatePipe(pair + ReadEnd, pair + WriteEnd, security, 0) == 0
                || Win32.SetHandleInformation(pair[PipeEnds - 1 - child], Win32.HandleInherits, 0) == 0)
            {
                IoError failure = Win32.LastError();
                CloseAll(ends);
                return failure;
            }

            startup[FirstHandleWord + stream] = pair[child];
        }

        nint* information = stackalloc nint[InformationWords];
        if (Win32.CreateProcessW(null, line, null, null, 1, 0, null, directory, startup, information) == 0)
        {
            IoError failure = Win32.LastError();
            CloseAll(ends);
            return failure;
        }

        _ = Win32.CloseHandle(information[ThreadWord]);
        Process process = default;
        process._handle = information[ProcessWord];
        process._id = *(int*)(information + IdentifierWord);
        process._state = Running;
        if (input) process.StandardInput = Keep(ends, 0, WriteEnd);
        if (output) process.StandardOutput = Keep(ends, 1, ReadEnd);
        if (error) process.StandardError = Keep(ends, 2, ReadEnd);
        CloseAll(ends);
        return process;
    }

    private static File Keep(nint* ends, int stream, int end)
    {
        int slot = stream * PipeEnds + end;
        var kept = new File { Handle = ends[slot] };
        ends[slot] = 0;
        return kept;
    }

    private static void CloseAll(nint* ends)
    {
        for (int i = 0; i < StandardStreams * PipeEnds; i++)
        {
            if (ends[i] != 0)
            {
                _ = Win32.CloseHandle(ends[i]);
                ends[i] = 0;
            }
        }
    }
}
#endif
