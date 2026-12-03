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
            (int status, string errors) = Start(executable, directory, test);
            if (status == Success)
            {
                passed++;
                Console.Out.WriteLine("ok " + test);
            }
            else
            {
                failed++;
                Console.Out.WriteLine("fail " + test);
                Console.Out.Write(errors);
            }
        }

        int skipped = runnable ? 0 : tests.Count;
        Console.Out.WriteLine(passed + " passed, " + failed + " failed" + (skipped > 0 ? ", " + skipped + " not run" : string.Empty));
        return failed == 0 && skipped == 0 ? Success : Failure;
    }

    private static (int Status, string Errors) Start(string executable, string directory, string test)
    {
        var start = new ProcessStartInfo(executable)
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            WorkingDirectory = directory,
        };
        start.ArgumentList.Add(RunOption);
        start.ArgumentList.Add(test);
        using Process process = Process.Start(start)!;
        Task<string> printed = process.StandardOutput.ReadToEndAsync();
        string errors = process.StandardError.ReadToEnd();
        printed.Wait();
        process.WaitForExit();
        return (process.ExitCode, errors);
    }
}
