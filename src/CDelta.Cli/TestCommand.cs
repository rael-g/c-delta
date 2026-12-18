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

    public static int Run(IProcessRunner runner, CompilerOptions options, string? filter, string? runnerCommand = null, TestOutput? format = null)
    {
        format ??= new TestOutput(false, false, null);
        if (format.List)
        {
            return List(runner, options, filter, format.Json);
        }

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
                result.TestPanics,
                format,
                options.Plan?.PackageName ?? Path.GetFileNameWithoutExtension(options.Files[0]));
        }
        finally
        {
            output.Delete(true);
        }
    }

    private static int List(IProcessRunner runner, CompilerOptions options, string? filter, bool json)
    {
        BuildResult result = new BuildPipeline(runner, Environment.GetEnvironmentVariable).Build(options with { CheckOnly = true });
        DiagnosticStream.Write(result.Messages);
        if (result.ExitCode != Success)
        {
            return result.ExitCode;
        }

        foreach (string name in Selected(result.Tests, filter))
        {
            TestLocation location = result.TestLocations.GetValueOrDefault(name);
            Console.Out.WriteLine(json ? TestReport.Listing(name, location) : name + "\t" + location.File + "\t" + location.Line);
        }

        return Success;
    }

    private static List<string> Selected(IEnumerable<string> names, string? filter) =>
        [.. names.Where(name => filter is null || name.Contains(filter, StringComparison.Ordinal))];

    private static int Report(string executable, string directory, List<string> tests, string? command, StackResolver resolver, IReadOnlyDictionary<string, string> panics, TestOutput format, string package)
    {
        var results = new List<TestResult>();
        foreach (string test in tests)
        {
            if (format.Json)
            {
                Console.Out.WriteLine(TestReport.Started(test));
            }

            TestResult result = command is null ? new TestResult(test, TestOutcome.NotRun, string.Empty, TimeSpan.Zero) : Execute(command, executable, directory, test, resolver, panics);
            results.Add(result);
            Console.Out.Write(format.Json ? TestReport.Ended(result) + "\n" : TestReport.Line(result));
        }

        int passed = results.Count(result => result.Outcome == TestOutcome.Passed);
        int failed = results.Count(result => result.Outcome == TestOutcome.Failed);
        int notRun = results.Count(result => result.Outcome == TestOutcome.NotRun);
        int skipped = results.Count(result => result.Outcome == TestOutcome.Skipped);
        Console.Out.WriteLine(format.Json ? TestReport.Summary(passed, failed, skipped, notRun) : TestReport.Totals(passed, failed, skipped, notRun));
        if (format.JunitPath is { } path)
        {
            File.WriteAllText(path, TestReport.Junit(package, results));
        }

        return failed == 0 && notRun == 0 ? Success : Failure;
    }

    private static TestResult Execute(string command, string executable, string directory, string test, StackResolver resolver, IReadOnlyDictionary<string, string> panics)
    {
        long began = Stopwatch.GetTimestamp();
        (int status, string written) = Start(command, executable, directory, test);
        TimeSpan elapsed = Stopwatch.GetElapsedTime(began);
        string output = written.Replace("\r\n", "\n", StringComparison.Ordinal);
        if (panics.TryGetValue(test, out string? expected) ? Panicked(written, expected) : status == Success)
        {
            return new TestResult(test, TestOutcome.Passed, output, elapsed);
        }

        return new TestResult(test, TestOutcome.Failed, StackFilter.Apply(resolver, output), elapsed);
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
