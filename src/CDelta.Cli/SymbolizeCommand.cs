using CDelta.Driver;
using CDelta.Toolchain;

namespace CDelta.Cli;

internal static class SymbolizeCommand
{
    private const int Success = 0;
    private const int Failure = 1;

    private static readonly string[] _binaryExtensions = [string.Empty, ".exe", ".wasm"];

    public static int Run(IProcessRunner runner, string? report, string directory)
    {
        if (!Directory.Exists(directory) || report is not null && !File.Exists(report))
        {
            Console.Error.WriteLine(CommandLine.Usage);
            return Failure;
        }

        var builds = new List<StackSymbols>();
        foreach (string path in Directory.GetFiles(directory, "*" + StackSymbols.Extension))
        {
            string stem = path[..^StackSymbols.Extension.Length];
            string? binary = _binaryExtensions.Select(extension => stem + extension).FirstOrDefault(File.Exists);
            if (binary is not null && StackSymbols.Read(path, binary) is { } build)
            {
                builds.Add(build);
            }
        }

        string text = report is null ? Console.In.ReadToEnd() : File.ReadAllText(report);
        Console.Out.Write(StackFilter.Apply(new StackResolver(runner, PathSearch.Find, builds), text));
        return Success;
    }
}
