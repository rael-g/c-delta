namespace Std;

public enum IoError
{
    NotFound,
    AlreadyExists,
    AccessDenied,
    IsDirectory,
    NotDirectory,
    DirectoryNotEmpty,
    NameTooLong,
    InvalidName,
    NoSpaceLeft,
    ReadOnlyFileSystem,
    FileBusy,
    BrokenPipe,
    TooManyOpenFiles,
    SystemResources,
    InputOutput,
    InvalidSeek,
    Unseekable,
    Unexpected,
    EndOfStream,
    StreamTooLong,
    InvalidUtf8,
    OutOfMemory,
}
