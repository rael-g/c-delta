using System.Text;

namespace CDelta.Cli;

internal sealed class ProjectConsole : IDisposable
{
    private readonly Routed _output;
    private readonly Routed _error;
    private readonly TextWriter _terminalOutput;
    private readonly TextWriter _terminalError;

    public ProjectConsole()
    {
        _terminalOutput = Console.Out;
        _terminalError = Console.Error;
        _output = new Routed(_terminalOutput);
        _error = new Routed(_terminalError);
        Console.SetOut(_output);
        Console.SetError(_error);
    }

    public (int Code, string Output, string Error) Capture(Func<int> work)
    {
        var output = new StringWriter();
        var error = new StringWriter();
        _output.Target.Value = output;
        _error.Target.Value = error;
        try
        {
            return (work(), output.ToString(), error.ToString());
        }
        finally
        {
            _output.Target.Value = null;
            _error.Target.Value = null;
        }
    }

    public void Release(string output, string error)
    {
        _terminalOutput.Write(output);
        _terminalOutput.Flush();
        _terminalError.Write(error);
        _terminalError.Flush();
    }

    public void Log(string line)
    {
        _terminalError.WriteLine(line);
        _terminalError.Flush();
    }

    public void Dispose()
    {
        Console.SetOut(_terminalOutput);
        Console.SetError(_terminalError);
    }

    private sealed class Routed(TextWriter terminal) : TextWriter
    {
        public AsyncLocal<TextWriter?> Target { get; } = new();

        public override Encoding Encoding => terminal.Encoding;

        public override void Write(char value) => (Target.Value ?? terminal).Write(value);

        public override void Write(string? value) => (Target.Value ?? terminal).Write(value);

        public override void Write(char[] buffer, int index, int count) => (Target.Value ?? terminal).Write(buffer, index, count);

        public override void Write(ReadOnlySpan<char> buffer) => (Target.Value ?? terminal).Write(buffer);

        public override void Flush() => (Target.Value ?? terminal).Flush();
    }
}
