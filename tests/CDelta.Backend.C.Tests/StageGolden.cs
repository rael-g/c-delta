using CDelta.Backend.C;
using CDelta.Ir;
using CDelta.Tests;

namespace CDelta.Backend.C.Tests;

internal static class StageGolden
{
    public static CBackendOutput Generate(Module final, BackendOptions options, string name)
    {
        string text = IrPrinter.Print(final);
        CBackendOutput output = CBackend.Generate(final, options);
        Record(name + ".ir", text);
        Record(name + ".options", string.Join('\n', Arguments(options)) + "\n");
        Record(name + ".c", output.Program);
        Record(name + ".libc.c", output.Libc);
        Record(name + ".h", output.Header);
        Record(name + ".functions", output.Functions);
        Record(name + ".gdb.py", output.Formatters?.Gdb);
        Record(name + ".lldb.py", output.Formatters?.Lldb);
        Record(name + ".natvis", output.Formatters?.Natvis);
        return output;
    }

    private static void Record(string file, string? text)
    {
        if (text is not null)
        {
            GoldenFile.AssertMatches(Path.Combine(GoldenFile.AreaPath("CDelta.Backend.C.Tests", "Stage"), file), text);
        }
    }

    private static IEnumerable<string> Arguments(BackendOptions options)
    {
        (bool Set, string Flag)[] flags =
        [
            (options.LineDirectives, "--line-directives"),
            (options.LinkLibC, "--link-libc"),
            (options.SharedLibrary, "--shared"),
            (options.StackTraces, "--stack-traces"),
            (options.FrameCapture, "--frame-capture"),
            (options.DebugSymbols, "--debug-symbols"),
        ];
        return flags.Where(flag => flag.Set).Select(flag => flag.Flag)
            .Concat(options.PackageName.Length == 0 ? [] : ["--package", options.PackageName])
            .Concat((options.DependencyMajors ?? new Dictionary<string, int>())
                .SelectMany(major => new[] { "--dependency", major.Key + "=" + major.Value }));
    }
}
