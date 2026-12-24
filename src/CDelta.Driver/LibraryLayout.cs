namespace CDelta.Driver;

public sealed record LibraryLayout(
    string Prefix,
    string PackageName,
    string Version,
    bool Shared,
    string Target,
    string? Soname = null)
{
    private const string WindowsMarker = "-windows-";
    private const string MacosMarker = "-macos-";
    private const string MsvcMarker = "-msvc";

    public int Major => int.Parse(Version.Split('.')[0], System.Globalization.CultureInfo.InvariantCulture);

    public bool Windows => Target.Contains(WindowsMarker, StringComparison.Ordinal);

    public bool Macos => Target.Contains(MacosMarker, StringComparison.Ordinal);

    public string? NamedSoname => Shared && !Windows && !Macos ? Soname : null;

    public bool Msvc => Target.EndsWith(MsvcMarker, StringComparison.Ordinal);

    public string IncludeDirectory => Path.Combine(Prefix, "include");

    public string ShareDirectory => Path.Combine(Prefix, "share");

    public string LibraryDirectory => Path.Combine(Prefix, "lib");

    public string Header => Path.Combine(IncludeDirectory, PackageName + ".h");

    public string CMakeDirectory => Path.Combine(LibraryDirectory, "cmake", PackageName);

    public string PkgConfigFile => Path.Combine(LibraryDirectory, "pkgconfig", PackageName + ".pc");

    public string Artifact =>
        !Shared ? Path.Combine(LibraryDirectory, Msvc ? PackageName + ".lib" : "lib" + PackageName + ".a")
        : Windows ? Path.Combine(Prefix, "bin", PackageName + ".dll")
        : Macos ? Path.Combine(LibraryDirectory, "lib" + PackageName + "." + Major + ".dylib")
        : NamedSoname is { } named ? Path.Combine(LibraryDirectory, named)
        : Path.Combine(LibraryDirectory, "lib" + PackageName + ".so." + Version);

    public string? ImportLibrary =>
        Shared && Windows ? Path.Combine(LibraryDirectory, Msvc ? PackageName + ".lib" : "lib" + PackageName + ".dll.a") : null;

    public string SonameLink => Path.Combine(LibraryDirectory, "lib" + PackageName + ".so." + Major);

    public string DevelopmentLink => Path.Combine(LibraryDirectory, "lib" + PackageName + (Macos ? ".dylib" : ".so"));

    public IReadOnlyList<string> LinkerArguments =>
        !Shared ? []
        : Windows ? ["--out-implib," + ImportLibrary]
        : Macos ? ["-install_name", "@rpath/lib" + PackageName + "." + Major + ".dylib"]
        : ["-soname", LoadedName];

    public string LoadedName => NamedSoname ?? "lib" + PackageName + ".so." + Major;

    public void CreateLinks()
    {
        if (!Shared || Windows || NamedSoname is not null)
        {
            return;
        }

        string artifact = Path.GetFileName(Artifact);
        foreach (string link in Macos ? new[] { DevelopmentLink } : [SonameLink, DevelopmentLink])
        {
            if (link == Artifact)
            {
                continue;
            }

            if (File.Exists(link) || Directory.Exists(link))
            {
                File.Delete(link);
            }

            File.CreateSymbolicLink(link, link == DevelopmentLink && !Macos ? Path.GetFileName(SonameLink) : artifact);
        }
    }
}
