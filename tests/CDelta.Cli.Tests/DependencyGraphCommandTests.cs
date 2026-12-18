using System.Text.Json;
using System.Text.RegularExpressions;
using CDelta.Toolchain;

namespace CDelta.Cli.Tests;

[Collection("console")]
public sealed class DependencyGraphCommandTests
{
    private const int HostExit = 7;
    private const int Success = 0;
    private const int Failure = 1;
    private const int DigestLength = 12;

    [Fact]
    public void TheTextIsFiveTabSeparatedFieldsPerDependencyInOrdinalOrder()
    {
        using var sample = new Sample();

        (int status, string output, _) = Run("deps", sample.Root);

        Assert.Equal(Success, status);
        string[] lines = output.TrimEnd('\n').Split('\n');
        Assert.Equal(4, lines.Length);
        Assert.Equal($"CDelta.Std\t-\tstd\tStatic\t{sample.Root}(0)", lines[0]);
        Assert.Equal($"lib\t-\tproject\tStatic\t{sample.Root}(3)", lines[1]);
        Assert.Equal($"m\t-\tnative\tStatic\t{sample.Library}(3)", lines[2]);
        Assert.Matches(new Regex("^shapes\t[0-9a-f]{" + DigestLength + "}\tsource\tStatic\t" + Regex.Escape(sample.Root) + @"\(4\)$"), lines[3]);
    }

    [Fact]
    public void TheJsonIsAnArrayOfObjectsWithTheChainFromTheRoot()
    {
        using var sample = new Sample();

        (int status, string output, _) = Run("deps", sample.Root, "--json");

        Assert.Equal(Success, status);
        using var document = JsonDocument.Parse(output);
        JsonElement native = document.RootElement.EnumerateArray().Single(entry => entry.GetProperty("name").GetString() == "m");
        Assert.Equal("native", native.GetProperty("kind").GetString());
        Assert.Equal("Static", native.GetProperty("linkage").GetString());
        Assert.Equal(sample.Library, native.GetProperty("decidedBy").GetProperty("path").GetString());
        Assert.Equal(3, native.GetProperty("decidedBy").GetProperty("line").GetInt32());
        Assert.Equal(["root", "lib", "m"], native.GetProperty("via").EnumerateArray().Select(name => name.GetString()));
    }

    [Fact]
    public void ADirectoryWithNoProjectOrTwoIsAnError()
    {
        string directory = Directory.CreateTempSubdirectory("cdc-deps").FullName;
        try
        {
            (int none, _, string noneError) = Run("deps", directory);
            Assert.Equal(Failure, none);
            Assert.Contains("error CD0001", noneError, StringComparison.Ordinal);

            File.WriteAllText(Path.Combine(directory, "one.csproj"), "<Project />");
            File.WriteAllText(Path.Combine(directory, "two.csproj"), "<Project />");
            (int two, _, string twoError) = Run("deps", directory);
            Assert.Equal(Failure, two);
            Assert.Contains("error CD0001", twoError, StringComparison.Ordinal);
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    private static (int Status, string Output, string Error) Run(params string[] args)
    {
        var output = new StringWriter();
        var error = new StringWriter();
        TextWriter previousOutput = Console.Out;
        TextWriter previousError = Console.Error;
        string mode = DiagnosticStream.Mode;
        Console.SetOut(output);
        Console.SetError(error);
        DiagnosticStream.Mode = "never";
        try
        {
            return (Program.Dispatch(args, new ProcessRunner(), new RefusingHost()), output.ToString(), error.ToString());
        }
        finally
        {
            Console.SetOut(previousOutput);
            Console.SetError(previousError);
            DiagnosticStream.Mode = mode;
        }
    }

    private sealed class RefusingHost : IDotnetHost
    {
        public int Run(IReadOnlyList<string> arguments) => HostExit;
    }

    private sealed class Sample : IDisposable
    {
        private readonly string _directory = Directory.CreateTempSubdirectory("cdc-deps").FullName;

        public Sample()
        {
            Directory.CreateDirectory(Path.Combine(_directory, "vendor"));
            File.WriteAllText(Path.Combine(_directory, "vendor", "shapes.c"), "int shapes(void) { return 1; }\n");
            Library = Write("lib", "<NativeLibrary Include=\"m\" Linkage=\"Static\" />");
            Root = Write("root", "<ProjectReference Include=\"../lib/lib.csproj\" />", "<SourceReference Include=\"shapes\" Path=\"../vendor\" Sources=\"*.c\" />");
        }

        public string Root { get; }

        public string Library { get; }

        public void Dispose() => Directory.Delete(_directory, true);

        private string Write(string name, params string[] items)
        {
            string project = Path.Combine(_directory, name, name + ".csproj");
            Directory.CreateDirectory(Path.GetDirectoryName(project)!);
            File.WriteAllText(project, "<Project>\n  <ItemGroup>\n" + string.Concat(items.Select(item => "    " + item + "\n")) + "  </ItemGroup>\n</Project>\n");
            return project;
        }
    }
}
