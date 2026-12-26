using System.Text;

namespace CDelta.Driver;

public static class LibraryPackage
{
    public static string CMakeConfig(LibraryLayout layout, IReadOnlyList<(string Name, bool Static, string? PkgConfig)> libraries, string? cppLibrary)
    {
        string name = layout.PackageName;
        var text = new StringBuilder();
        text.Append("get_filename_component(cdelta_prefix \"${CMAKE_CURRENT_LIST_DIR}/../../..\" ABSOLUTE)\n\n");
        text.Append("if(NOT TARGET ").Append(name).Append("::").Append(name).Append(")\n");
        text.Append("  add_library(").Append(name).Append("::").Append(name).Append(' ').Append(layout.Shared ? "SHARED" : "STATIC").Append(" IMPORTED)\n");
        text.Append("  set_target_properties(").Append(name).Append("::").Append(name).Append(" PROPERTIES\n");
        text.Append("    IMPORTED_LOCATION \"${cdelta_prefix}/").Append(Relative(layout, layout.Artifact)).Append("\"\n");
        if (layout.ImportLibrary is { } import)
        {
            text.Append("    IMPORTED_IMPLIB \"${cdelta_prefix}/").Append(Relative(layout, import)).Append("\"\n");
        }

        if (layout.Shared && !layout.Windows)
        {
            text.Append("    IMPORTED_SONAME \"").Append(layout.Macos ? "@rpath/lib" + name + "." + layout.Major + ".dylib" : layout.LoadedName).Append("\"\n");
        }

        text.Append("    INTERFACE_INCLUDE_DIRECTORIES \"${cdelta_prefix}/include\")\n");
        if (!layout.Shared)
        {
            var dependencies = new List<string>();
            var pkgConfigs = libraries.Where(library => library.PkgConfig is not null).ToList();
            if (pkgConfigs.Count > 0)
            {
                text.Append("  include(CMakeFindDependencyMacro)\n  find_dependency(PkgConfig)\n");
                foreach ((string library, bool _, string? pkg) in pkgConfigs)
                {
                    string variable = "cdelta_" + name + "_" + Sanitize(library);
                    text.Append("  pkg_check_modules(").Append(variable).Append(" REQUIRED IMPORTED_TARGET ").Append(pkg).Append(")\n");
                    dependencies.Add("PkgConfig::" + variable);
                }
            }

            dependencies.AddRange(libraries.Where(library => library.PkgConfig is null).Select(library => library.Name));
            if (cppLibrary is not null)
            {
                dependencies.Add(cppLibrary);
            }

            if (dependencies.Count > 0)
            {
                text.Append("  set_property(TARGET ").Append(name).Append("::").Append(name)
                    .Append(" PROPERTY INTERFACE_LINK_LIBRARIES \"").Append(string.Join(';', dependencies)).Append("\")\n");
            }
        }

        text.Append("endif()\n");
        return text.ToString();
    }

    public static string CMakeVersion(LibraryLayout layout)
    {
        var text = new StringBuilder();
        text.Append("set(PACKAGE_VERSION \"").Append(layout.Version).Append("\")\n");
        text.Append("if(PACKAGE_FIND_VERSION VERSION_GREATER PACKAGE_VERSION)\n  set(PACKAGE_VERSION_COMPATIBLE FALSE)\n");
        text.Append("elseif(PACKAGE_FIND_VERSION_MAJOR AND NOT PACKAGE_FIND_VERSION_MAJOR EQUAL ").Append(layout.Major).Append(")\n  set(PACKAGE_VERSION_COMPATIBLE FALSE)\n");
        text.Append("else()\n  set(PACKAGE_VERSION_COMPATIBLE TRUE)\n  if(PACKAGE_FIND_VERSION STREQUAL PACKAGE_VERSION)\n    set(PACKAGE_VERSION_EXACT TRUE)\n  endif()\nendif()\n");
        return text.ToString();
    }

    public static string PkgConfig(LibraryLayout layout, IReadOnlyList<(string Name, bool Static, string? PkgConfig)> libraries, string? cppLibrary)
    {
        var text = new StringBuilder();
        text.Append("prefix=${pcfiledir}/../..\nlibdir=${prefix}/lib\nincludedir=${prefix}/include\n\n");
        text.Append("Name: ").Append(layout.PackageName).Append('\n');
        text.Append("Description: ").Append(layout.PackageName).Append('\n');
        text.Append("Version: ").Append(layout.Version).Append('\n');
        text.Append("Cflags: -I${includedir}\n");
        text.Append("Libs: -L${libdir} -l").Append(layout.NamedSoname is { } named ? ":" + named : layout.PackageName).Append('\n');
        string[] required = [.. libraries.Where(library => library.PkgConfig is not null).Select(library => library.PkgConfig!)];
        if (required.Length > 0)
        {
            text.Append("Requires.private: ").Append(string.Join(", ", required)).Append('\n');
        }

        List<string> privateLibraries = [.. libraries.Where(library => library.PkgConfig is null).Select(library => "-l" + library.Name)];
        if (cppLibrary is not null)
        {
            privateLibraries.Add("-l" + cppLibrary);
        }

        if (privateLibraries.Count > 0)
        {
            text.Append("Libs.private: ").Append(string.Join(' ', privateLibraries)).Append('\n');
        }

        return text.ToString();
    }

    public static string CMakeLists(
        string packageName,
        string version,
        IReadOnlyList<string> sources,
        bool cpp,
        bool assembly,
        IReadOnlyList<(string Name, bool Static, string? PkgConfig)> libraries,
        CarriedStdC? std,
        CScope generated,
        IReadOnlyList<CScope> packages,
        IReadOnlyList<(string Path, string Flags)> flagged)
    {
        var text = new StringBuilder();
        text.Append("cmake_minimum_required(VERSION 3.15)\n");
        text.Append("project(").Append(packageName).Append(" VERSION ").Append(version).Append(" LANGUAGES C").Append(cpp ? " CXX" : string.Empty).Append(assembly ? " ASM" : string.Empty).Append(")\n\n");
        text.Append("add_library(").Append(packageName);
        Paths(text, sources.Concat(std?.Sources ?? []));

        text.Append(")\n");
        text.Append("add_library(").Append(packageName).Append("::").Append(packageName).Append(" ALIAS ").Append(packageName).Append(")\n");
        text.Append("target_include_directories(").Append(packageName).Append(" PUBLIC \"${CMAKE_CURRENT_SOURCE_DIR}\")\n");
        text.Append("set_target_properties(").Append(packageName).Append(" PROPERTIES C_STANDARD 11 C_STANDARD_REQUIRED ON C_VISIBILITY_PRESET hidden POSITION_INDEPENDENT_CODE ON)\n");
        if (std is not null)
        {
            text.Append("if(MSVC)\n  set(CDELTA_FORCED_INCLUDE /FI)\nelse()\n  set(CDELTA_FORCED_INCLUDE -include)\nendif()\n");
        }

        string forced = std is null ? string.Empty : "${CDELTA_FORCED_INCLUDE} " + Quoted(std.Header);
        Scope(text, generated, forced);
        foreach (CScope package in packages)
        {
            Scope(text, package, string.Empty);
        }

        foreach ((string path, string flags) in flagged)
        {
            string[] options = flags.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (options.Length > 0)
            {
                SourceProperties(text, [path], "COMPILE_OPTIONS \"" + string.Join(';', options.Select(Listed)) + "\"");
            }
        }

        if (std is not null)
        {
            string searched = string.Join(' ', std.IncludeDirectories.Select(directory => "-I" + Quoted(directory)));
            SourceProperties(text, std.Sources, "COMPILE_DEFINITIONS " + StdCRename.UnitDefine + " COMPILE_FLAGS \"" + forced + " " + searched + "\"");
        }

        if (libraries.Count > 0)
        {
            text.Append("target_link_libraries(").Append(packageName).Append(" PUBLIC ").Append(string.Join(' ', libraries.Select(library => library.Name))).Append(")\n");
        }

        return text.ToString();
    }

    private static void Scope(StringBuilder text, CScope scope, string forced)
    {
        var properties = new List<string>();
        if (scope.Defines.Count > 0)
        {
            properties.Add("COMPILE_DEFINITIONS \"" + string.Join(';', scope.Defines.Select(Escaped)) + "\"");
        }

        string[] flags = [.. new[] { forced }.Where(flag => flag.Length > 0), .. scope.IncludeDirectories.Select(directory => "-I" + Searched(directory))];
        if (flags.Length > 0)
        {
            properties.Add("COMPILE_FLAGS \"" + string.Join(' ', flags) + "\"");
        }

        if (scope.Sources.Count > 0 && properties.Count > 0)
        {
            SourceProperties(text, scope.Sources, string.Join(' ', properties));
        }
    }

    private static string Escaped(string value) =>
        value.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("\"", "\\\"", StringComparison.Ordinal).Replace("$", "\\$", StringComparison.Ordinal);

    private static string Listed(string value) =>
        Escaped(value).Replace(";", "\\;", StringComparison.Ordinal);

    private static string Searched(string directory) =>
        Path.IsPathRooted(directory) ? "\\\"" + Escaped(directory) + "\\\"" : Quoted(Escaped(directory));

    private static string Quoted(string carried) => "\\\"${CMAKE_CURRENT_SOURCE_DIR}/" + carried + "\\\"";

    private static void SourceProperties(StringBuilder text, IReadOnlyList<string> sources, string properties)
    {
        text.Append("set_source_files_properties(");
        Paths(text, sources);
        text.Append("\n  PROPERTIES ").Append(properties).Append(")\n");
    }

    private static void Paths(StringBuilder text, IEnumerable<string> paths)
    {
        foreach (string path in paths)
        {
            text.Append("\n  \"").Append(Listed(path)).Append('"');
        }
    }

    private static string Relative(LibraryLayout layout, string path) =>
        Path.GetRelativePath(layout.Prefix, path).Replace('\\', '/');

    private static string Sanitize(string value) => new([.. value.Select(c => char.IsAsciiLetterOrDigit(c) ? c : '_')]);
}
