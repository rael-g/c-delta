namespace Std;

internal static class Errno
{
    public const int Interrupted = 4;
    public const int CrossDevice = 18;
#if OS_MACOS || OS_FREEBSD
    public const int TryAgain = 35;
#else
    public const int TryAgain = 11;
#endif

#if OS_WASI
    private const int InvalidArgument = 28;
    private const int IllegalSeek = 70;
    private const int NotPermitted = 63;
    private const int NoEntry = 44;
    private const int Input = 29;
    private const int NoMemory = 48;
    private const int Access = 2;
    private const int Busy = 10;
    public const int Exists = 20;
    private const int NotADirectory = 54;
    private const int ADirectory = 31;
    private const int FileTableFull = 41;
    private const int ProcessFilesFull = 33;
    private const int TextBusy = 74;
    private const int NoSpace = 51;
    private const int ReadOnly = 69;
    private const int Pipe = 64;
    private const int TooLongName = 37;
    private const int NotEmpty = 55;
    private const int NoBuffers = 42;
    private const int Quota = 19;
#elif OS_MACOS || OS_FREEBSD
    private const int InvalidArgument = 22;
    private const int IllegalSeek = 29;
    private const int NotPermitted = 1;
    private const int NoEntry = 2;
    private const int Input = 5;
    private const int NoMemory = 12;
    private const int Access = 13;
    private const int Busy = 16;
    public const int Exists = 17;
    private const int NotADirectory = 20;
    private const int ADirectory = 21;
    private const int FileTableFull = 23;
    private const int ProcessFilesFull = 24;
    private const int TextBusy = 26;
    private const int NoSpace = 28;
    private const int ReadOnly = 30;
    private const int Pipe = 32;
    private const int TooLongName = 63;
    private const int NotEmpty = 66;
    private const int NoBuffers = 55;
    private const int Quota = 69;
#else
    private const int InvalidArgument = 22;
    private const int IllegalSeek = 29;
    private const int NotPermitted = 1;
    private const int NoEntry = 2;
    private const int Input = 5;
    private const int NoMemory = 12;
    private const int Access = 13;
    private const int Busy = 16;
    public const int Exists = 17;
    private const int NotADirectory = 20;
    private const int ADirectory = 21;
    private const int FileTableFull = 23;
    private const int ProcessFilesFull = 24;
    private const int TextBusy = 26;
    private const int NoSpace = 28;
    private const int ReadOnly = 30;
    private const int Pipe = 32;
    private const int TooLongName = 36;
    private const int NotEmpty = 39;
    private const int NoBuffers = 105;
    private const int Quota = 122;
#endif

    public static IoError ToError(int code)
    {
        if (code == NoEntry) return IoError.NotFound;
        if (code == Exists) return IoError.AlreadyExists;
        if (code == Access || code == NotPermitted) return IoError.AccessDenied;
        if (code == ADirectory) return IoError.IsDirectory;
        if (code == NotADirectory) return IoError.NotDirectory;
        if (code == NotEmpty) return IoError.DirectoryNotEmpty;
        if (code == TooLongName) return IoError.NameTooLong;
        if (code == NoSpace || code == Quota) return IoError.NoSpaceLeft;
        if (code == ReadOnly) return IoError.ReadOnlyFileSystem;
        if (code == Busy || code == TextBusy) return IoError.FileBusy;
        if (code == Pipe) return IoError.BrokenPipe;
        if (code == ProcessFilesFull || code == FileTableFull) return IoError.TooManyOpenFiles;
        if (code == NoMemory || code == NoBuffers) return IoError.SystemResources;
        if (code == Input) return IoError.InputOutput;
        if (code == IllegalSeek) return IoError.Unseekable;
        return IoError.Unexpected;
    }

    public static IoError ToSeekError(int code) => code == InvalidArgument ? IoError.InvalidSeek : ToError(code);

    static class Tests
    {
        [Test]
        static Result ToErrorMapsTheCodesOfTheTable()
        {
            Assert.Equal(IoError.NotFound, ToError(NoEntry)).Try();
            Assert.Equal(IoError.AlreadyExists, ToError(Exists)).Try();
            Assert.Equal(IoError.AccessDenied, ToError(Access)).Try();
            Assert.Equal(IoError.AccessDenied, ToError(NotPermitted)).Try();
            Assert.Equal(IoError.IsDirectory, ToError(ADirectory)).Try();
            Assert.Equal(IoError.NotDirectory, ToError(NotADirectory)).Try();
            Assert.Equal(IoError.DirectoryNotEmpty, ToError(NotEmpty)).Try();
            Assert.Equal(IoError.NameTooLong, ToError(TooLongName)).Try();
            Assert.Equal(IoError.NoSpaceLeft, ToError(NoSpace)).Try();
            Assert.Equal(IoError.NoSpaceLeft, ToError(Quota)).Try();
            Assert.Equal(IoError.ReadOnlyFileSystem, ToError(ReadOnly)).Try();
            Assert.Equal(IoError.FileBusy, ToError(Busy)).Try();
            Assert.Equal(IoError.FileBusy, ToError(TextBusy)).Try();
            Assert.Equal(IoError.BrokenPipe, ToError(Pipe)).Try();
            Assert.Equal(IoError.TooManyOpenFiles, ToError(ProcessFilesFull)).Try();
            Assert.Equal(IoError.TooManyOpenFiles, ToError(FileTableFull)).Try();
            Assert.Equal(IoError.SystemResources, ToError(NoMemory)).Try();
            Assert.Equal(IoError.SystemResources, ToError(NoBuffers)).Try();
            Assert.Equal(IoError.InputOutput, ToError(Input)).Try();
            Assert.Equal(IoError.Unseekable, ToError(IllegalSeek)).Try();
            Assert.Equal(IoError.Unexpected, ToError(9999)).Try();
            return Assert.Equal(IoError.Unexpected, ToError(0));
        }

        [Test]
        static Result ToSeekErrorMapsInvalidArgumentToInvalidSeek()
        {
            Assert.Equal(IoError.InvalidSeek, ToSeekError(InvalidArgument)).Try();
            Assert.Equal(IoError.Unseekable, ToSeekError(IllegalSeek)).Try();
            return Assert.Equal(IoError.NotFound, ToSeekError(NoEntry));
        }

        [Test]
        static Result TheNamedCodesHaveTheirPlatformValues()
        {
            Assert.Equal(4, Errno.Interrupted).Try();
            Assert.Equal(18, Errno.CrossDevice).Try();
            Assert.True(Errno.TryAgain == 11 || Errno.TryAgain == 35).Try();
            return Assert.Equal(17, Errno.Exists);
        }
    }
}
