using CDelta.Frontend.CSharp;

namespace CDelta.Driver;

public static class LibraryLocator
{
    public const string StdPackage = "CDelta.Std";
    private const string LibraryVariable = "CDELTA_LIB";
    private const string CorelibDirectory = "corelib";
    private const string StdDirectory = "std";
    private const string SourcesDirectory = "sources";
    private const string BuildDirectory = "lib";
    private const string StdReferencesFile = "CDelta.Std.Sources.props";
    private const string CMakeDirectory = "cmake";
    private const string CMakePackageName = "CDelta";
    private const string CorelibFile = "CDelta.Corelib.dll";
    private const string CSourcePattern = "*.c";
    private const string StdCSymbolsFile = "CSymbols.txt";

    public static IReadOnlyList<string> StdSources(Func<string, string?> environment)
    {
        string directory = StdRoot(environment);
        return Directory.Exists(directory)
            ? [.. SourceFiles.Enumerate(directory).Order(StringComparer.Ordinal)]
            : [];
    }

    public static IReadOnlyList<string> StdCSources(string root) =>
        [.. Directory.EnumerateFiles(root, CSourcePattern, SearchOption.AllDirectories).Order(StringComparer.Ordinal)];

    public static string StdCSymbols(string root) => Path.Combine(root, StdCSymbolsFile);

    public static string StdReferences(string root) => Path.Combine(root, StdReferencesFile);

    public static string ShippedSources(Func<string, string?> environment) => Path.Combine(Root(environment), SourcesDirectory);

    public static bool IsStdProject(string projectPath, Func<string, string?> environment)
    {
        string directory = Path.GetDirectoryName(Path.GetFullPath(projectPath))!;
        return string.Equals(directory, StdRoot(environment), StringComparison.Ordinal)
            || (Path.GetFileName(directory) == StdDirectory && Directory.Exists(Path.Combine(Path.GetDirectoryName(directory)!, CorelibDirectory)));
    }

    public static bool IsCorelibProject(string projectPath) =>
        Path.GetFileNameWithoutExtension(projectPath) == "CDelta.Corelib" && Path.GetFileName(Path.GetDirectoryName(Path.GetFullPath(projectPath))) == CorelibDirectory;

    public static string StdRoot(Func<string, string?> environment) =>
        Path.Combine(Root(environment), StdDirectory);

    public static bool CorelibMatchesCompiler(string corelib, Version? compiler)
    {
        try
        {
            var identity = System.Reflection.AssemblyName.GetAssemblyName(corelib);
            return identity.Name == "CDelta.Corelib" && identity.Version == compiler;
        }
        catch (Exception exception) when (exception is BadImageFormatException or FileNotFoundException or DirectoryNotFoundException)
        {
            return false;
        }
    }

    public static string CMakePackage(Func<string, string?> environment) =>
        Path.Combine(Root(environment), CMakeDirectory, CMakePackageName);

    public static string Corelib(Func<string, string?> environment) => Path.Combine(Root(environment), CorelibDirectory, CorelibFile);

    private static string Root(Func<string, string?> environment) =>
        Path.GetFullPath(environment(LibraryVariable) ?? Path.Combine(AppContext.BaseDirectory, BuildDirectory));
}
