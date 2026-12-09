#if OS_WINDOWS
namespace Std;

public unsafe partial struct File
{
    private const int InformationWords = 13;
    private const int AttributeWord = 0;
    private const int WriteTimeLowWord = 5;
    private const int WriteTimeHighWord = 6;
    private const int SizeHighWord = 8;
    private const int SizeLowWord = 9;
    private const int WordBits = 32;
    private const long EpochDistance = 116444736000000000;
    private const long NanosecondsPerTick = 100;

    /// <summary>Opens <c>path</c> in <c>mode</c> with <c>access</c>; a combination the modes exclude, such as <c>Append</c> with read access, is illegal behavior.</summary>
    public static Result<File, IoError> Open(string path, FileMode mode, FileAccess access)
    {
        RequireCompatible(mode, access);
        if (mode == FileMode.Append)
        {
            return OpenWith(path, Win32.AppendData, Win32.OpenAlways);
        }

        uint rights = access == FileAccess.Read ? Win32.GenericRead : access == FileAccess.Write ? Win32.GenericWrite : Win32.GenericRead | Win32.GenericWrite;
        uint disposition = mode == FileMode.CreateNew ? Win32.CreateNew
            : mode == FileMode.Create ? Win32.CreateAlways
            : mode == FileMode.Truncate ? Win32.TruncateExisting
            : mode == FileMode.OpenOrCreate ? Win32.OpenAlways
            : Win32.OpenExisting;
        return OpenWith(path, rights, disposition);
    }

    /// <summary>Opens <c>path</c> for reading.</summary>
    public static Result<File, IoError> OpenRead(string path) => OpenWith(path, Win32.GenericRead, Win32.OpenExisting);

    /// <summary>Creates or truncates <c>path</c> for writing.</summary>
    public static Result<File, IoError> Create(string path) => OpenWith(path, Win32.GenericWrite, Win32.CreateAlways);

    private static Result<File, IoError> OpenWith(string path, uint rights, uint disposition)
    {
        ushort* name = stackalloc ushort[WideText.Capacity];
        _ = WideText.Terminate(path, name).Try();
        nint handle = Win32.CreateFileW(name, rights, Win32.ShareRead, null, disposition, Win32.NormalAttributes, 0);
        if (handle == Win32.InvalidHandle)
        {
            return Win32.PathError(name);
        }

        return new File { Handle = handle };
    }

    private Result<int, IoError> Receive(Span<byte> buffer)
    {
        if (buffer.Length == 0)
        {
            return 0;
        }

        fixed (byte* bytes = buffer)
        {
            uint count = 0;
            if (Win32.ReadFile(Handle, bytes, (uint)buffer.Length, &count, null) == 0)
            {
                uint code = Win32.GetLastError();
                if (code == Win32.BrokenPipe)
                {
                    return 0;
                }

                return Win32.Error(code);
            }

            return (int)count;
        }
    }

    private Result<Void, IoError> Send(ReadOnlySpan<byte> buffer)
    {
        fixed (byte* bytes = buffer)
        {
            int written = 0;
            while (written < buffer.Length)
            {
                uint count = 0;
                if (Win32.WriteFile(Handle, bytes + written, (uint)(buffer.Length - written), &count, null) == 0)
                {
                    return Win32.LastError();
                }

                written += (int)count;
            }
        }

        return default;
    }

    /// <summary>Closes the file and drops the error of closing.</summary>
    public void Dispose()
    {
        _ = Win32.CloseHandle(Handle);
    }

    /// <summary>Moves the position and returns the new one; before the start is <c>InvalidSeek</c> and a pipe or terminal is <c>Unseekable</c>.</summary>
    public Result<long, IoError> Seek(long offset, SeekOrigin origin)
    {
        if ((uint)origin > (uint)SeekOrigin.End)
        {
            Defect.Illegal("seek origin is not a member of SeekOrigin"u8);
        }

        if (Win32.GetFileType(Handle) != Win32.DiskFile)
        {
            return IoError.Unseekable;
        }

        long position = 0;
        if (Win32.SetFilePointerEx(Handle, offset, &position, (uint)origin) == 0)
        {
            return Win32.LastError();
        }

        return position;
    }

    /// <summary>Deletes the file; a missing file succeeds.</summary>
    public static Result<Void, IoError> Delete(string path)
    {
        ushort* name = stackalloc ushort[WideText.Capacity];
        _ = WideText.Terminate(path, name).Try();
        if (Win32.DeleteFileW(name) == 0)
        {
            IoError error = Win32.PathError(name);
            if (error != IoError.NotFound)
            {
                return error;
            }
        }

        return default;
    }

    /// <summary>Returns whether <c>path</c> names an existing entry that is not a directory, following links; false on any error.</summary>
    public static bool Exists(string path) => GetStatus(path).TryGet(out FileStatus status, out _) && status.Kind != FileKind.Directory;

    /// <summary>Returns the status of <c>path</c>, following links; a link to a missing target is <c>NotFound</c>.</summary>
    public static Result<FileStatus, IoError> GetStatus(string path)
    {
        ushort* name = stackalloc ushort[WideText.Capacity];
        _ = WideText.Terminate(path, name).Try();
        nint handle = Win32.CreateFileW(name, Win32.ReadAttributes, Win32.ShareAll, null, Win32.OpenExisting, Win32.BackupSemantics, 0);
        if (handle == Win32.InvalidHandle)
        {
            return Win32.LastError();
        }

        var opened = new File { Handle = handle };
        Defer(() => opened.Dispose());
        return opened.GetStatus();
    }

    /// <summary>Moves the file <c>sourceFileName</c> to <c>destFileName</c>.</summary>
    public static Result<Void, IoError> Move(string sourceFileName, string destFileName)
    {
        ushort* source = stackalloc ushort[WideText.Capacity];
        ushort* target = stackalloc ushort[WideText.Capacity];
        _ = WideText.Terminate(sourceFileName, source).Try();
        _ = WideText.Terminate(destFileName, target).Try();
        uint attributes = Win32.GetFileAttributesW(source);
        if (attributes == Win32.NoAttributes || (attributes & Win32.DirectoryAttribute) != 0)
        {
            return IoError.NotFound;
        }

        if (Win32.MoveFileExW(source, target, Win32.CopyAllowed) == 0)
        {
            return Win32.LastError();
        }

        return default;
    }

    /// <summary>Copies the file <c>sourceFileName</c> to <c>destFileName</c>.</summary>
    public static Result<Void, IoError> Copy(string sourceFileName, string destFileName)
    {
        ushort* source = stackalloc ushort[WideText.Capacity];
        ushort* target = stackalloc ushort[WideText.Capacity];
        _ = WideText.Terminate(sourceFileName, source).Try();
        _ = WideText.Terminate(destFileName, target).Try();
        if (Win32.CopyFileW(source, target, 1) == 0)
        {
            return Win32.PathError(source);
        }

        return default;
    }

    /// <summary>Returns the status of the open file.</summary>
    public Result<FileStatus, IoError> GetStatus()
    {
        uint* information = stackalloc uint[InformationWords];
        if (Win32.GetFileInformationByHandle(Handle, information) == 0)
        {
            return Win32.LastError();
        }

        uint attributes = information[AttributeWord];
        long written = ((long)information[WriteTimeHighWord] << WordBits) | information[WriteTimeLowWord];
        return new FileStatus
        {
            Kind = (attributes & Win32.DirectoryAttribute) != 0 ? FileKind.Directory : FileKind.File,
            Length = ((long)information[SizeHighWord] << WordBits) | information[SizeLowWord],
            LastWriteTimeUnixNanoseconds = (written - EpochDistance) * NanosecondsPerTick,
        };
    }
}
#endif
