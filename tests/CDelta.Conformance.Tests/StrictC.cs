using System.Diagnostics;
using CDelta.Diagnostics;
using CDelta.Driver;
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

    private static readonly string[] _sanitizers = ["-fsanitize=address,undefined,function", "-fno-sanitize-recover=all"];

    public static void Check(string stem, BuildResult built, string directory)
    {
        string headers = Path.Combine(Path.GetDirectoryName(stem)!, "headers");
        List<string> sources = [.. built.GeneratedC.Where(file => !file.EndsWith(HeaderExtension, StringComparison.Ordinal))];
        Compile("gcc", ["-fsyntax-only"], headers, sources);
        string program = Path.Combine(directory, "sanitized");
        List<string> objects = built.CarriesStdC ? StdObjects(directory) : [];
        Compile("clang", [.. _sanitizers, "-o", program], headers, [.. sources, .. objects]);
        if (!File.Exists(stem + ".panic"))
        {
            Run(stem, program);
        }
    }

    private static List<string> StdObjects(string directory)
    {
        var diagnostics = new DiagnosticBag();
        var std = StdC.Load(new ProcessRunner(), Environment.GetEnvironmentVariable, diagnostics);
        Assert.True(std is not null, string.Join("\n", diagnostics.Items.Select(DiagnosticFormatter.Format)));
        List<string> objects = [];
        foreach (string source in std.Sources)
        {
            string compiled = Path.Combine(directory, Path.GetFileNameWithoutExtension(source) + ".std.o");
            List<string> arguments =
            [
                .. _sanitizers,
                "-c",
                "-o",
                compiled,
                .. std.IncludeDirectories.Select(include => "-I" + include),
                source,
            ];
            Run("clang", arguments);
            objects.Add(compiled);
        }

        return objects;
    }

    private static void Run(string compiler, IReadOnlyList<string> arguments)
    {
        ToolResult compiled = new ProcessRunner().Run(compiler, arguments);
        Assert.True(compiled.ExitCode == 0, compiled.CommandLine + "\n" + compiled.StandardError);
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
        Run(compiler, arguments);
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
