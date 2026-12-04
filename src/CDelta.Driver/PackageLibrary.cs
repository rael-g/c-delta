namespace CDelta.Driver;

internal sealed record PackageLibrary(string PackageName, string Target, string OutputDirectory, string Intermediate)
{
    private const string WindowsMarker = "-windows-";
    private const string MacosMarker = "-macos-";

    private bool Windows => Target.Contains(WindowsMarker, StringComparison.Ordinal);

    private bool Macos => Target.Contains(MacosMarker, StringComparison.Ordinal);

    private string FileName => Windows ? PackageName + ".dll" : "lib" + PackageName + (Macos ? ".dylib" : ".so");

    public string Path => System.IO.Path.Combine(OutputDirectory, FileName);

    public string Linked => Windows ? System.IO.Path.Combine(Intermediate, "lib" + PackageName + ".dll.a") : Path;

    public IReadOnlyList<string> LinkerArguments =>
        Windows ? ["--export-all-symbols", "--out-implib," + Linked]
        : Macos ? ["-install_name", "@rpath/" + FileName]
        : ["-soname", FileName];
}
