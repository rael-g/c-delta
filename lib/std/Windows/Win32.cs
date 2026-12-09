#if OS_WINDOWS
namespace Std;

internal static unsafe class Win32
{
    public const uint FirstStandardHandle = 0xFFFFFFF6;
    public const nint InvalidHandle = -1;
    public const uint GenericRead = 0x80000000;
    public const uint GenericWrite = 0x40000000;
    public const uint AppendData = 0x00100004;
    public const uint ShareRead = 1;
    public const uint ShareAll = 7;
    public const uint ReadAttributes = 0x80;
    public const uint BackupSemantics = 0x02000000;
    public const uint CreateNew = 1;
    public const uint CreateAlways = 2;
    public const uint OpenExisting = 3;
    public const uint OpenAlways = 4;
    public const uint TruncateExisting = 5;
    public const uint NormalAttributes = 0x80;
    public const uint DirectoryAttribute = 0x10;
    public const uint ReparseAttribute = 0x400;
    public const uint NoAttributes = 0xFFFFFFFF;
    public const uint DiskFile = 1;
    public const uint CopyAllowed = 2;
    public const uint Forever = 0xFFFFFFFF;
    public const uint UseStandardHandles = 0x100;
    public const uint HandleInherits = 1;

    public const uint FileNotFound = 2;
    public const uint PathNotFound = 3;
    public const uint TooManyOpenFiles = 4;
    public const uint AccessDenied = 5;
    public const uint NotEnoughMemory = 8;
    public const uint OutOfMemory = 14;
    public const uint WriteProtect = 19;
    public const uint SharingViolation = 32;
    public const uint LockViolation = 33;
    public const uint HandleDiskFull = 39;
    public const uint FileExists = 80;
    public const uint BrokenPipe = 109;
    public const uint DiskFull = 112;
    public const uint InvalidName = 123;
    public const uint NegativeSeek = 131;
    public const uint NoMoreFiles = 18;
    public const uint DirectoryNotEmpty = 145;
    public const uint AlreadyExists = 183;
    public const uint VariableNotFound = 203;
    public const uint FileNameTooLong = 206;
    public const uint NoData = 232;
    public const uint DirectoryName = 267;
    public const uint IoDevice = 1117;

    [DllImport("kernel32")]
    public static extern uint GetLastError();

    [DllImport("kernel32")]
    public static extern nint GetStdHandle(uint which);

    [DllImport("kernel32")]
    public static extern nint CreateFileW(ushort* name, uint access, uint share, void* security, uint disposition, uint flags, nint template);

    [DllImport("kernel32")]
    public static extern int ReadFile(nint handle, byte* bytes, uint count, uint* done, void* overlapped);

    [DllImport("kernel32")]
    public static extern int WriteFile(nint handle, byte* bytes, uint count, uint* done, void* overlapped);

    [DllImport("kernel32")]
    public static extern int CloseHandle(nint handle);

    [DllImport("kernel32")]
    public static extern uint GetFileType(nint handle);

    [DllImport("kernel32")]
    public static extern int SetFilePointerEx(nint handle, long distance, long* position, uint origin);

    [DllImport("kernel32")]
    public static extern int GetFileInformationByHandle(nint handle, uint* information);

    [DllImport("kernel32")]
    public static extern uint GetFileAttributesW(ushort* name);

    [DllImport("kernel32")]
    public static extern int DeleteFileW(ushort* name);

    [DllImport("kernel32")]
    public static extern int MoveFileExW(ushort* source, ushort* target, uint flags);

    [DllImport("kernel32")]
    public static extern int CopyFileW(ushort* source, ushort* target, int failIfExists);

    [DllImport("kernel32")]
    public static extern int CreateDirectoryW(ushort* name, void* security);

    [DllImport("kernel32")]
    public static extern int RemoveDirectoryW(ushort* name);

    [DllImport("kernel32")]
    public static extern uint GetCurrentDirectoryW(uint capacity, ushort* buffer);

    [DllImport("kernel32")]
    public static extern int SetCurrentDirectoryW(ushort* name);

    [DllImport("kernel32")]
    public static extern nint FindFirstFileW(ushort* pattern, uint* found);

    [DllImport("kernel32")]
    public static extern int FindNextFileW(nint search, uint* found);

    [DllImport("kernel32")]
    public static extern int FindClose(nint search);

    [DllImport("kernel32")]
    public static extern uint GetTempPathW(uint capacity, ushort* buffer);

    [DllImport("kernel32")]
    public static extern uint GetCurrentProcessId();

    [DllImport("kernel32")]
    public static extern ulong GetTickCount64();

    [DllImport("kernel32")]
    public static extern uint GetEnvironmentVariableW(ushort* name, ushort* value, uint capacity);

    [DllImport("kernel32")]
    public static extern int CreatePipe(nint* read, nint* write, void* security, uint size);

    [DllImport("kernel32")]
    public static extern int SetHandleInformation(nint handle, uint mask, uint flags);

    [DllImport("kernel32")]
    public static extern int CreateProcessW(ushort* application, ushort* commandLine, void* processSecurity, void* threadSecurity, int inherit, uint flags, void* environment, ushort* directory, void* startup, void* information);

    [DllImport("kernel32")]
    public static extern uint WaitForSingleObject(nint handle, uint milliseconds);

    [DllImport("kernel32")]
    public static extern int GetExitCodeProcess(nint process, uint* code);

    [DllImport("kernel32")]
    public static extern int TerminateProcess(nint process, uint code);

    public static IoError Error(uint code)
    {
        if (code == FileNotFound || code == PathNotFound) return IoError.NotFound;
        if (code == FileExists || code == AlreadyExists) return IoError.AlreadyExists;
        if (code == AccessDenied) return IoError.AccessDenied;
        if (code == DirectoryName) return IoError.NotDirectory;
        if (code == DirectoryNotEmpty) return IoError.DirectoryNotEmpty;
        if (code == FileNameTooLong) return IoError.NameTooLong;
        if (code == InvalidName) return IoError.InvalidName;
        if (code == DiskFull || code == HandleDiskFull) return IoError.NoSpaceLeft;
        if (code == WriteProtect) return IoError.ReadOnlyFileSystem;
        if (code == SharingViolation || code == LockViolation) return IoError.FileBusy;
        if (code == BrokenPipe || code == NoData) return IoError.BrokenPipe;
        if (code == TooManyOpenFiles) return IoError.TooManyOpenFiles;
        if (code == NotEnoughMemory || code == OutOfMemory) return IoError.SystemResources;
        if (code == IoDevice) return IoError.InputOutput;
        if (code == NegativeSeek) return IoError.InvalidSeek;
        return IoError.Unexpected;
    }

    public static IoError LastError() => Error(GetLastError());

    public static IoError PathError(ushort* name)
    {
        uint code = GetLastError();
        if (code != AccessDenied && code != DirectoryName && code != InvalidName)
        {
            return Error(code);
        }

        uint attributes = GetFileAttributesW(name);
        if (attributes == NoAttributes)
        {
            return Error(code);
        }

        bool directory = (attributes & DirectoryAttribute) != 0;
        if (code == AccessDenied)
        {
            return directory ? IoError.IsDirectory : IoError.AccessDenied;
        }

        return directory ? Error(code) : IoError.NotDirectory;
    }
}
#endif
