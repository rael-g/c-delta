using System.Diagnostics;
using CDelta.Toolchain;

namespace CDelta.Conformance.Tests;

internal static class StrictC
{
    private const string Mode = "Debug";
    private const string Variable = "CDELTA_STRICT_C";
    private const string Disabled = "off";

    public static bool Covers(string mode, string target) =>
        mode == Mode && target == CaseDiscovery.Host() && Environment.GetEnvironmentVariable(Variable) != Disabled;

    public static void Check(string stem, IReadOnlyList<string> generated, string directory)
    {
        string program = Path.Combine(directory, "sanitized");
        foreach (string compiler in new[] { "clang", "gcc" })
        {
            var arguments = new List<string> { "-std=c11", "-Wall", "-Wextra", "-pedantic", "-O0", "-g" };
            if (compiler == "clang")
            {
                arguments.Add("-Werror");
            }

            if (compiler == "gcc")
            {
                arguments.Add("-fsanitize=address,undefined");
                arguments.Add("-fno-sanitize-recover=undefined");
            }
            else
            {
                arguments.Add("-fsyntax-only");
            }

            string headers = Path.Combine(Path.GetDirectoryName(stem)!, "headers");
            if (Directory.Exists(headers))
            {
                arguments.Add("-I" + headers);
            }

            arguments.AddRange(generated);
            if (compiler == "gcc")
            {
                arguments.Add("-o");
                arguments.Add(program);
            }

            ToolResult compiled = new ProcessRunner().Run(compiler, arguments);
            Assert.True(compiled.ExitCode == 0, compiled.CommandLine + "\n" + compiled.StandardError);
        }

        if (File.Exists(stem + ".panic"))
        {
            return;
        }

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
