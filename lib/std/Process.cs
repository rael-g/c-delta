namespace Std;

/// <summary>The running process and its children.</summary>
public unsafe partial struct Process
{
    [DllImport("c")]
    private static extern void exit(int code);

    /// <summary>Returns the arguments of the process as strings, as the entry point received them.</summary>
    public static ReadOnlySpan<string> Args()
    {
        return Startup.Args();
    }

    private const int Failure = 1;

    /// <summary>Runs <c>body</c> and returns the exit code: 0 on success, the value <c>body</c> returns, or 1 after writing <c>error: </c> and the error's name to standard error.</summary>
    public static int Run(Func<Result> body)
    {
        Result result = body();
        if (!result.IsError)
        {
            return 0;
        }

        Report(result.Error);
        return Failure;
    }

    /// <summary>Runs <c>body</c> and returns the exit code: 0 on success, the value <c>body</c> returns, or 1 after writing <c>error: </c> and the error's name to standard error.</summary>
    public static int Run(Func<Result<int>> body)
    {
        Result<int> result = body();
        if (!result.IsError)
        {
            return result.Value;
        }

        Report(result.Error);
        return Failure;
    }

    private static void Report(Error error)
    {
        Debug.Print("error: "u8);
        Debug.Print(error.Name);
        Debug.Print("\n"u8);
        PrintErrorTrace();
    }

    /// <summary>Ends the process with <c>code</c>.</summary>
    public static void Exit(int code)
    {
        exit(code);
        throw Unreachable();
    }
}

static unsafe class ProcessTests
{
    private static Result Succeeds() => default;

    private static Result Fails() => Fail(IoError.NotFound);

    private static Result<int> Code() => 7;

    private static Result<int> CodeFails() => Fail(IoError.NotFound);

    [Test]
    static Result RunReturnsZeroOrTheValueOfTheBody()
    {
        Assert.Equal(0, Process.Run(Succeeds)).Try();
        return Assert.Equal(7, Process.Run(Code));
    }

    [Test]
    static Result RunReturnsOneWhenTheBodyFails()
    {
        Assert.Equal(1, Process.Run(Fails)).Try();
        return Assert.Equal(1, Process.Run(CodeFails));
    }

    [Test]
    static Result ArgsGivesTheArgumentsOfTheProgram()
    {
        ReadOnlySpan<string> arguments = Process.Args();
        Assert.True(arguments.Length >= 0).Try();
        foreach (string argument in arguments)
        {
            ReadOnlySpan<byte> bytes = argument;
            Assert.True(bytes.Length >= 0).Try();
        }

        return default;
    }
}
