using CDelta.Driver;

namespace CDelta.Driver.Tests;

public sealed class LibraryPackageTests
{
    private static readonly (string Name, bool Static, string? PkgConfig)[] _libraries =
    [
        ("m", false, null),
        ("z", false, "zlib"),
    ];

    private static LibraryLayout Layout(string target, bool shared) => new("/out", "geometry", "2.3.4", shared, target);

    [Theory]
    [InlineData("x86_64-linux-gnu", false, "/out/lib/libgeometry.a")]
    [InlineData("x86_64-linux-gnu", true, "/out/lib/libgeometry.so.2.3.4")]
    [InlineData("aarch64-macos-none", true, "/out/lib/libgeometry.2.dylib")]
    [InlineData("x86_64-windows-gnu", true, "/out/bin/geometry.dll")]
    [InlineData("x86_64-windows-msvc", false, "/out/lib/geometry.lib")]
    public void TheArtifactFollowsTheTargetAndTheKind(string target, bool shared, string expected) =>
        Assert.Equal(expected, Layout(target, shared).Artifact.Replace('\\', '/'));

    [Fact]
    public void ASharedLibraryCarriesItsMajorVersionInTheSoname() =>
        Assert.Equal(["-soname", "libgeometry.so.2"], Layout("x86_64-linux-gnu", true).LinkerArguments);

    [Fact]
    public void ThePkgConfigFileSeparatesPkgConfigDependenciesFromTheOthers()
    {
        string text = LibraryPackage.PkgConfig(Layout("x86_64-linux-gnu", false), _libraries, "c++");

        Assert.Contains("Version: 2.3.4\n", text, StringComparison.Ordinal);
        Assert.Contains("Libs: -L${libdir} -lgeometry\n", text, StringComparison.Ordinal);
        Assert.Contains("Requires.private: zlib\n", text, StringComparison.Ordinal);
        Assert.Contains("Libs.private: -lm -lc++\n", text, StringComparison.Ordinal);
    }

    [Fact]
    public void TheCMakeConfigOfAStaticLibraryLinksItsDependencies()
    {
        string text = LibraryPackage.CMakeConfig(Layout("x86_64-linux-gnu", false), _libraries, null);

        Assert.Contains("find_dependency(PkgConfig)", text, StringComparison.Ordinal);
        Assert.Contains("pkg_check_modules(cdelta_geometry_z REQUIRED IMPORTED_TARGET zlib)", text, StringComparison.Ordinal);
        Assert.Contains("INTERFACE_LINK_LIBRARIES \"PkgConfig::cdelta_geometry_z;m\"", text, StringComparison.Ordinal);
    }

    [Fact]
    public void TheCMakeVersionAcceptsTheSameMajorVersion()
    {
        string text = LibraryPackage.CMakeVersion(Layout("x86_64-linux-gnu", false));

        Assert.Contains("set(PACKAGE_VERSION \"2.3.4\")", text, StringComparison.Ordinal);
        Assert.Contains("NOT PACKAGE_FIND_VERSION_MAJOR EQUAL 2", text, StringComparison.Ordinal);
    }

    [Fact]
    public void TheCMakeListsDeclaresTheLibraryTargetAndItsAlias()
    {
        string text = LibraryPackage.CMakeLists("geometry", "2.3.4", ["geometry.c", "extra.cpp"], true, false, _libraries, null, new CScope([], [], []), [], []);

        Assert.Contains("project(geometry VERSION 2.3.4 LANGUAGES C CXX)", text, StringComparison.Ordinal);
        Assert.Contains("add_library(geometry::geometry ALIAS geometry)", text, StringComparison.Ordinal);
        Assert.Contains("C_VISIBILITY_PRESET hidden", text, StringComparison.Ordinal);
        Assert.Contains("POSITION_INDEPENDENT_CODE ON", text, StringComparison.Ordinal);
        Assert.Contains("target_link_libraries(geometry PUBLIC m z)", text, StringComparison.Ordinal);
    }
}
