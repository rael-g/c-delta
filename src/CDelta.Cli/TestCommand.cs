using System.Diagnostics;
using CDelta.Driver;
using CDelta.Toolchain;

namespace CDelta.Cli;

internal static class TestCommand
{
    private const int Success = 0;
    private const int Failure = 1;
    private const string RunOption = "--run";
    private const string NativeTarget = "native";
    private const string UnixShell = "/bin/sh";
    private const string UnixShellOption = "-c";
    private const string UnixJoinedStreams = "exec \"$0\" \"$@\" 2>&1";
    private const string WindowsShell = "cmd.exe";

    public static int Run(IProcessRunner runner, CompilerOptions options, string? filter)
    {
        DirectoryInfo output = Directory.CreateTempSubdirectory("cdelta-test");
        try
        {
            string executable = Path.Combine(output.FullName, "tests" + (OperatingSystem.IsWindows() ? ".exe" : string.Empty));
            var pipeline = new BuildPipeline(runner, Environment.GetEnvironmentVariable);
            BuildResult result = pipeline.Build(options with { OutputPath = executable });
            foreach (string message in result.Messages)
            {
                Console.Error.WriteLine(message);
            }

            if (result.ExitCode != Success)
            {
                return result.ExitCode;
            }

            string directory = options.Plan?.Directory ?? Path.GetDirectoryName(Path.GetFullPath(options.Files[0]))!;
            bool runnable = options.Target == NativeTarget || options.Target == HostTarget.Resolve();
            return Report(
                executable,
                directory,
                [.. result.Tests.Where(name => filter is null || name.Contains(filter, StringComparison.Ordinal))],
                runnable);
        }
        finally
        {
            output.Delete(true);
        }
    }

    private static int Report(string executable, string directory, List<string> tests, bool runnable)
    {
        int passed = 0;
        int failed = 0;
        foreach (string test in runnable ? tests : [])
        {
            (int status, string written) = Start(executable, directory, test);
            if (status == Success)
            {
                passed++;
                Console.Out.WriteLine("ok " + test);
            }
            else
            {
                failed++;
                Console.Out.WriteLine("fail " + test);
                Console.Out.Write(written);
            }
        }

        int skipped = runnable ? 0 : tests.Count;
        Console.Out.WriteLine(passed + " passed, " + failed + " failed" + (skipped > 0 ? ", " + skipped + " not run" : string.Empty));
        return failed == 0 && skipped == 0 ? Success : Failure;
    }

    private static (int Status, string Written) Start(string executable, string directory, string test)
    {
        ProcessStartInfo start = JoinedStreams(executable, test);
        start.UseShellExecute = false;
        start.RedirectStandardOutput = true;
        start.WorkingDirectory = directory;
        using Process process = Process.Start(start)!;
        string written = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        return (process.ExitCode, written);
    }

    private static ProcessStartInfo JoinedStreams(string executable, string test)
    {
        if (OperatingSystem.IsWindows())
        {
            return new ProcessStartInfo(WindowsShell, "/s /c \"\"" + executable + "\" " + RunOption + " \"" + test + "\" 2>&1\"");
        }

        return new ProcessStartInfo(UnixShell, [UnixShellOption, UnixJoinedStreams, executable, RunOption, test]);
    }
}
