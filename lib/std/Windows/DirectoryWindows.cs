#if OS_WINDOWS
namespace Std;

public static unsafe partial class Directory
{
    private const int FoundWords = 148;
    private const int FoundAttributeWord = 0;
    private const int FoundNameOffset = 44;
    private const ushort Backslash = '\\';
    private const ushort Slash = '/';
    private const ushort Colon = ':';
    private const ushort Wildcard = '*';
    private const ushort Dot = '.';
    private const int PatternLength = 2;

    public static Result<Void, IoError> CreateDirectory(string path)
    {
        ushort* name = stackalloc ushort[WideText.Capacity];
        int length = WideText.Terminate(path, name).Try();
        for (int i = 1; i < length; i++)
        {
            if (IsSeparator(name[i]) && !IsSeparator(name[i - 1]) && name[i - 1] != Colon)
            {
                ushort separator = name[i];
                name[i] = 0;
                bool present = IsDirectory(name);
                Result<Void, IoError> parent = default;
                if (!present)
                {
                    parent = Make(name);
                }

                name[i] = separator;
                _ = parent.Try();
            }
        }

        return Make(name);
    }

    public static Result<string, IoError> GetCurrentDirectory(IAllocator allocator)
    {
        ushort* name = stackalloc ushort[WideText.Capacity];
        uint length = Win32.GetCurrentDirectoryW((uint)WideText.Capacity, name);
        if (length == 0 || length >= (uint)WideText.Capacity)
        {
            return Win32.LastError();
        }

        if (!WideText.Copy(allocator, name, (int)length).TryGet(out string copy, out _))
        {
            return IoError.OutOfMemory;
        }

        return copy;
    }

    public static Result<Void, IoError> SetCurrentDirectory(string path)
    {
        ushort* name = stackalloc ushort[WideText.Capacity];
        _ = WideText.Terminate(path, name).Try();
        if (Win32.SetCurrentDirectoryW(name) == 0)
        {
            return Win32.LastError();
        }

        return default;
    }

    public static bool Exists(string path)
    {
        ushort* name = stackalloc ushort[WideText.Capacity];
        return !WideText.Terminate(path, name).IsError && IsDirectory(name);
    }

    public static Result<Void, IoError> Delete(string path, bool recursive)
    {
        ushort* name = stackalloc ushort[WideText.Capacity];
        int length = WideText.Terminate(path, name).Try();
        uint attributes = Win32.GetFileAttributesW(name);
        if (attributes == Win32.NoAttributes)
        {
            return Win32.LastError();
        }

        if ((attributes & Win32.DirectoryAttribute) == 0)
        {
            return IoError.NotDirectory;
        }

        if (!recursive || (attributes & Win32.ReparseAttribute) != 0)
        {
            return Remove(name);
        }

        return DeleteTree(name, length);
    }

    private static bool IsSeparator(ushort unit) => unit == Backslash || unit == Slash;

    private static bool IsDirectory(ushort* name)
    {
        uint attributes = Win32.GetFileAttributesW(name);
        return attributes != Win32.NoAttributes && (attributes & Win32.DirectoryAttribute) != 0;
    }

    private static Result<Void, IoError> Make(ushort* name)
    {
        if (Win32.CreateDirectoryW(name, null) != 0)
        {
            return default;
        }

        uint code = Win32.GetLastError();
        if (IsDirectory(name))
        {
            return default;
        }

        return Win32.Error(code);
    }

    private static Result<Void, IoError> Remove(ushort* name)
    {
        if (Win32.RemoveDirectoryW(name) == 0)
        {
            return Win32.LastError();
        }

        return default;
    }

    private static Result<Void, IoError> DeleteTree(ushort* path, int length)
    {
        if (length + PatternLength >= WideText.Capacity)
        {
            return IoError.NameTooLong;
        }

        uint* found = stackalloc uint[FoundWords];
        path[length] = Backslash;
        path[length + 1] = Wildcard;
        path[length + PatternLength] = 0;
        nint search = Win32.FindFirstFileW(path, found);
        path[length] = 0;
        if (search == Win32.InvalidHandle)
        {
            return Win32.LastError();
        }

        Result<Void, IoError> emptied = DeleteFound(search, found, path, length);
        _ = Win32.FindClose(search);
        path[length] = 0;
        emptied.Try();
        return Remove(path);
    }

    private static Result<Void, IoError> DeleteFound(nint search, uint* found, ushort* path, int length)
    {
        while (true)
        {
            ushort* name = (ushort*)((byte*)found + FoundNameOffset);
            bool own = name[0] == Dot && (name[1] == 0 || (name[1] == Dot && name[PatternLength] == 0));
            if (!own)
            {
                int end = length + 1;
                for (int i = 0; name[i] != 0; i++)
                {
                    if (end + 1 >= WideText.Capacity)
                    {
                        return IoError.NameTooLong;
                    }

                    path[end++] = name[i];
                }

                path[length] = Backslash;
                path[end] = 0;
                uint attributes = found[FoundAttributeWord];
                if ((attributes & Win32.DirectoryAttribute) == 0)
                {
                    if (Win32.DeleteFileW(path) == 0)
                    {
                        return Win32.LastError();
                    }
                }
                else if ((attributes & Win32.ReparseAttribute) != 0)
                {
                    Remove(path).Try();
                }
                else
                {
                    DeleteTree(path, end).Try();
                }
            }

            if (Win32.FindNextFileW(search, found) == 0)
            {
                uint code = Win32.GetLastError();
                if (code == Win32.NoMoreFiles)
                {
                    return default;
                }

                return Win32.Error(code);
            }
        }
    }
}
#endif
