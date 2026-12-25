using CDelta.Frontend.CSharp;

namespace CDelta.Driver;

public static class LibraryLocator
{
    public const string StdPackage = "CDelta.Std";
    private const string LibraryVariable = "CDELTA_LIB";
    private const string CorelibDirectory = "corelib";
    private const string StdDirectory = "std";
    private const string CMakeDirectory = "cmake";
    private const string CMakePackageName = "CDelta";
    private const string CorelibFile = "CDelta.Corelib.dll";
    private const string CSourcePattern = "*.c";
    private const string CHeaderPattern = "*.h";
    private const string StdCSymbolsFile = "CSymbols.txt";
    private const string StdCLicensePath = "Crypto/BearSSL/LICENSE.txt";
    private static readonly string[] _stdIncludeDirectories = ["Crypto/BearSSL/inc", "Crypto/BearSSL/src"];

    public static IReadOnlyList<string> StdSources(Func<string, string?> environment)
    {
        string directory = StdRoot(environment);
        return Directory.Exists(directory)
            ? [.. SourceFiles.Enumerate(directory).Order(StringComparer.Ordinal)]
            : [];
    }

    public static IReadOnlyList<string> StdCSources(string root) =>
        [.. Directory.EnumerateFiles(root, CSourcePattern, SearchOption.AllDirectories).Order(StringComparer.Ordinal)];

    public static IReadOnlyList<string> StdCIncludeDirectories(string root) =>
        [.. _stdIncludeDirectories.Select(directory => Path.Combine(root, directory))];

    public static IReadOnlyList<string> StdCFiles(string root) =>
        [
            .. StdCSources(root),
            .. StdCIncludeDirectories(root).SelectMany(directory => Directory.EnumerateFiles(directory, CHeaderPattern, SearchOption.AllDirectories)),
            StdCLicense(root),
        ];

    public static string StdCSymbols(string root) => Path.Combine(root, StdCSymbolsFile);

    public static string StdCLicense(string root) => Path.Combine(root, StdCLicensePath);

    public static bool IsStdProject(string projectPath, Func<string, string?> environment)
    {
        string directory = Path.GetDirectoryName(Path.GetFullPath(projectPath))!;
        return string.Equals(directory, StdRoot(environment), StringComparison.Ordinal)
            || (Path.GetFileName(directory) == StdDirectory && Directory.Exists(Path.Combine(Path.GetDirectoryName(directory)!, CorelibDirectory)));
    }

    public static bool IsCorelibProject(string projectPath) =>
        Path.GetFileNameWithoutExtension(projectPath) == "CDelta.Corelib" && Path.GetFileName(Path.GetDirectoryName(Path.GetFullPath(projectPath))) == CorelibDirectory;

    public static string StdRoot(Func<string, string?> environment) =>
        Path.GetFullPath(Path.Combine(environment(LibraryVariable) ?? Path.Combine(AppContext.BaseDirectory, "lib"), StdDirectory));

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
        Path.GetFullPath(Path.Combine(environment(LibraryVariable) ?? Path.Combine(AppContext.BaseDirectory, "lib"), CMakeDirectory, CMakePackageName));

    public static string Corelib(Func<string, string?> environment)
    {
        string? root = environment(LibraryVariable);
        string libDirectory = root ?? Path.Combine(AppContext.BaseDirectory, "lib");
        return Path.Combine(libDirectory, CorelibDirectory, CorelibFile);
    }
}
