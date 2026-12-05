using System.Diagnostics;
using CDelta.Toolchain;

namespace CDelta.Conformance.Tests;

internal static class StrictC
{
    private const string Mode = "Debug";
    private const string Variable = "CDELTA_STRICT_C";
    private const string Disabled = "off";
    private const string HeaderExtension = ".h";

    public static bool Covers(string mode, string target) =>
        mode == Mode && target == CaseDiscovery.Host() && Environment.GetEnvironmentVariable(Variable) != Disabled;

    public static void Check(string stem, IReadOnlyList<string> generated, string directory)
    {
        string headers = Path.Combine(Path.GetDirectoryName(stem)!, "headers");
        List<string> sources = [.. generated.Where(file => !file.EndsWith(HeaderExtension, StringComparison.Ordinal))];
        Compile("gcc", ["-fsyntax-only"], headers, sources);
        string program = Path.Combine(directory, "sanitized");
        Compile("clang", ["-fsanitize=address,undefined,function", "-fno-sanitize-recover=all", "-o", program], headers, sources);
        if (!File.Exists(stem + ".panic"))
        {
            Run(stem, program);
        }
    }

    private static void Compile(string compiler, IReadOnlyList<string> action, string headers, IReadOnlyList<string> sources)
    {
        var arguments = new List<string> { "-std=c11", "-O0", "-g", "-Wall", "-Wextra", "-Werror", "-pedantic" };
        arguments.AddRange(action);
        if (Directory.Exists(headers))
        {
            arguments.Add("-I" + headers);
        }

        arguments.AddRange(sources);
        ToolResult compiled = new ProcessRunner().Run(compiler, arguments);
        Assert.True(compiled.ExitCode == 0, compiled.CommandLine + "\n" + compiled.StandardError);
    }

    private static void Run(string stem, string program)
    {
        var start = new ProcessStartInfo(program) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
        using Process process = Process.Start(start)!;
        string output = process.StandardOutput.ReadToEnd();
        string error = process.StandardError.ReadToEnd();
        process.WaitForExit();
        int expectedExit = File.Exists(stem + ".exitcode") ? int.Parse(File.ReadAllText(stem + ".exitcode").Trim()) : 0;
        Assert.True(process.ExitCode == expectedExit, "exit " + process.ExitCode + "\n" + error);
        if (File.Exists(stem + ".stdout"))
        {
            Assert.Equal(File.ReadAllText(stem + ".stdout"), output);
        }
    }
}
