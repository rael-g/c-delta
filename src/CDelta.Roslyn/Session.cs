using System.Runtime.InteropServices;
using System.Text;
using CDelta.Diagnostics;
using CDelta.Frontend.CSharp;
using CDelta.Frontend.CSharp.Rules;
using CDelta.Ir;

namespace CDelta.Roslyn;

/// <summary>One project bound by the C# frontend, kept while its documents change.</summary>
public sealed class Session
{
    private const string StdPackage = "CDelta.Std";
    private const string BuildMode = "Debug";
    private const string SourcePattern = "*.cs";

    private static readonly string[] _outputDirectories = ["bin", "obj"];

    private readonly string _directory;
    private readonly CSharpProject _project;
    private (string Diagnostics, string Ir)? _bound;

    public Session(string lib, string project)
    {
        _directory = Path.GetFullPath(project);
        string standard = Path.Combine(lib, "std");
        List<SourceInput> std = [.. Sources(standard).Select(file => new SourceInput(file, StdPackage + "/" + Path.GetFileName(file), File.ReadAllText(file)))];
        List<SourceInput> own = [.. Sources(_directory).Select(file => Document(file, File.ReadAllText(file)))];
        _project = new CSharpProject(
            own,
            Path.Combine(lib, "corelib", Module.CorelibPackage + ".dll"),
            Path.GetFileName(_directory),
            BuildSymbols.For(HostTriple(), BuildMode),
            SubsetAnalyzers.Create(),
            [new SourcePackage(StdPackage, std, [])]);
    }

    public string Diagnostics => Bound().Diagnostics;

    public string Ir => Bound().Ir;

    public void Change(string path, string text)
    {
        _project.Change(Document(Path.GetFullPath(path), text));
        _bound = null;
    }

    private static string HostTriple() =>
        (RuntimeInformation.OSArchitecture == Architecture.Arm64 ? "aarch64" : "x86_64")
        + (OperatingSystem.IsWindows() ? "-windows-gnu" : OperatingSystem.IsMacOS() ? "-macos-none" : "-linux-gnu");

    private static IEnumerable<string> Sources(string directory) =>
        Directory.GetFiles(directory, SourcePattern, SearchOption.AllDirectories)
            .Where(file => !Path.GetRelativePath(directory, file).Split(Path.DirectorySeparatorChar).Any(part => _outputDirectories.Contains(part)))
            .Order(StringComparer.Ordinal);

    private SourceInput Document(string path, string text) => new(path, Path.GetRelativePath(_directory, path).Replace('\\', '/'), text);

    private (string Diagnostics, string Ir) Bound()
    {
        if (_bound is { } known)
        {
            return known;
        }

        var bag = new DiagnosticBag();
        CSharpFrontend frontend = _project.Bind(bag);
        var messages = new StringBuilder();
        foreach (string error in frontend.BindingErrors)
        {
            messages.Append(error).Append('\n');
        }

        string ir = string.Empty;
        if (frontend.BindingErrors.Count == 0)
        {
            frontend.DeclareRoots();
            for (int i = 0; i < frontend.Module.Functions.Count; i++)
            {
                var function = new FunctionId(i);
                if (frontend.Lower(function) is { } body)
                {
                    frontend.Builder.SetBody(function, body);
                }
            }

            ir = IrPrinter.Print(frontend.Module);
        }

        foreach (Diagnostic item in bag.Items)
        {
            messages.Append(DiagnosticFormatter.Format(item)).Append('\n');
        }

        _bound = (messages.ToString(), ir);
        return _bound.Value;
    }
}
