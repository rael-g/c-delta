using System.Diagnostics;
using CDelta.Driver;
using CDelta.Toolchain;

namespace CDelta.Cli;

internal static class TestCommand
{
    private const int Success = 0;
    private const int Failure = 1;
    private const string PanicPrefix = "panic: ";
    private const string RunOption = "--run";
    private const string NativeTarget = "native";
    private const string UnixShell = "/bin/sh";
    private const string UnixShellOption = "-c";
    private const string UnixRunnerPrefix = "exec ";
    private const string UnixJoinedStreams = " \"$0\" \"$@\" 2>&1";
    private const string WindowsMarker = "-windows-";
    private const string WindowsShell = "cmd.exe";

    public static int Run(IProcessRunner runner, CompilerOptions options, string? filter, string? runnerCommand = null)
    {
        DirectoryInfo output = Directory.CreateTempSubdirectory("cdelta-test");
        try
        {
            string? host = HostTarget.Resolve();
            string target = options.Target == NativeTarget ? options.Plan?.Target ?? NativeTarget : options.Target;
            target = target == NativeTarget ? host ?? NativeTarget : target;
            bool windows = target.Contains(WindowsMarker, StringComparison.Ordinal);
            string executable = Path.Combine(output.FullName, "tests" + (windows ? ".exe" : string.Empty));
            var pipeline = new BuildPipeline(runner, Environment.GetEnvironmentVariable);
            BuildResult result = pipeline.Build(options with { OutputPath = executable });
            DiagnosticStream.Write(result.Messages);

            if (result.ExitCode != Success)
            {
                return result.ExitCode;
            }

            string directory = options.Plan?.Directory ?? Path.GetDirectoryName(Path.GetFullPath(options.Files[0]))!;
            string? command = runnerCommand ?? TestRunners.Resolve(target, host, options.Plan?.TestRunner, Environment.GetEnvironmentVariable, PathSearch.Find, Directory.Exists);
            return Report(
                executable,
                directory,
                [.. result.Tests.Where(name => filter is null || name.Contains(filter, StringComparison.Ordinal))],
                command,
                Program.Resolver(runner, result.Symbols, executable),
                result.TestPanics);
        }
        finally
        {
            output.Delete(true);
        }
    }

    private static int Report(string executable, string directory, List<string> tests, string? command, StackResolver resolver, IReadOnlyDictionary<string, string> panics)
    {
        int passed = 0;
        int failed = 0;
        foreach (string test in command is null ? [] : tests)
        {
            (int status, string written) = Start(command!, executable, directory, test);
            if (panics.TryGetValue(test, out string? expected) ? Panicked(written, expected) : status == Success)
            {
                passed++;
                Console.Out.WriteLine("ok " + test);
            }
            else
            {
                failed++;
                Console.Out.WriteLine("fail " + test);
                Console.Out.Write(StackFilter.Apply(resolver, written.Replace("\r\n", "\n", StringComparison.Ordinal)));
            }
        }

        int skipped = command is null ? tests.Count : 0;
        Console.Out.WriteLine(passed + " passed, " + failed + " failed" + (skipped > 0 ? ", " + skipped + " not run" : string.Empty));
        return failed == 0 && skipped == 0 ? Success : Failure;
    }

    private static bool Panicked(string written, string expected) =>
        written.Replace("\r\n", "\n", StringComparison.Ordinal)
            .Split('\n')
            .Any(line => line.StartsWith(PanicPrefix, StringComparison.Ordinal) && line.Contains(expected, StringComparison.Ordinal));

    private static (int Status, string Written) Start(string command, string executable, string directory, string test)
    {
        ProcessStartInfo start = JoinedStreams(command, executable, test);
        start.UseShellExecute = false;
        start.RedirectStandardOutput = true;
        start.WorkingDirectory = directory;
        using Process process = Process.Start(start)!;
        string written = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        return (process.ExitCode, written);
    }

    private static ProcessStartInfo JoinedStreams(string command, string executable, string test)
    {
        if (OperatingSystem.IsWindows())
        {
            return new ProcessStartInfo(WindowsShell, "/s /c \"" + (command.Length == 0 ? string.Empty : command + " ") + "\"" + executable + "\" " + RunOption + " \"" + test + "\" 2>&1\"");
        }

        string script = UnixRunnerPrefix + command + UnixJoinedStreams;
        return new ProcessStartInfo(UnixShell, [UnixShellOption, script, executable, RunOption, test]);
    }
}
