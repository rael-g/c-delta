using System.Formats.Tar;
using System.IO.Compression;
using CDelta.Driver;
using CDelta.Toolchain;

namespace CDelta.Cli;

internal static class PublishCommand
{
    public const string Configuration = "Release";

    private const string LibraryOutputType = "Library";
    private const string SystemLinkage = "System";
    private const string WindowsMarker = "windows";
    private const string ZipExtension = ".zip";
    private const string TarExtension = ".tar.gz";
    private const string PublishDirectory = "publish";
    private const string LicensesDirectory = "licenses";
    private const int Success = 0;

    private static readonly string[] _licensePatterns = ["LICENSE*", "COPYING*", "NOTICE*"];

    public static int Run(IProcessRunner runner, CompilerOptions options, string? output)
    {
        ProjectPlan plan = options.Plan!;
        string directory = Path.GetFullPath(output ?? BuildPaths.ProjectOutputDirectory(plan, Configuration, options.Target));
        string name = plan.PackageName + "-" + plan.Version + "-" + options.Target;
        string staging = Path.Combine(BuildPaths.ProjectIntermediate(plan), PublishDirectory, name);
        if (Directory.Exists(staging))
        {
            Directory.Delete(staging, true);
        }

        Directory.CreateDirectory(staging);
        bool library = plan.OutputType == LibraryOutputType;
        string Placed(string root) => library ? root : Path.Combine(root, BuildPipeline.OutputName(plan, options.Target));

        BuildResult stripped = Build(runner, options with { OutputPath = Placed(staging), Stripped = true });
        if (stripped.ExitCode != Success)
        {
            return stripped.ExitCode;
        }

        if (stripped.Symbols is { } unwanted)
        {
            File.Delete(unwanted);
        }

        Directory.CreateDirectory(directory);
        BuildResult built = Build(runner, options with { OutputPath = Placed(directory) });
        if (built.ExitCode != Success)
        {
            return built.ExitCode;
        }

        if (built.Symbols is { } symbols && Path.GetDirectoryName(symbols) != directory)
        {
            File.Move(symbols, Path.Combine(directory, Path.GetFileName(symbols)), true);
        }

        CopyLicenses(plan, staging);
        if (built.CarriesStdC)
        {
            CopyStdLicense(staging);
        }

        Archive(staging, Path.Combine(directory, name), options.Target);
        return Success;
    }

    private static BuildResult Build(IProcessRunner runner, CompilerOptions options)
    {
        BuildResult result = new BuildPipeline(runner, Environment.GetEnvironmentVariable).Build(options);
        DiagnosticStream.Write(result.Messages);

        return result;
    }

    private static void CopyLicenses(ProjectPlan root, string staging)
    {
        foreach (ProjectPlan package in (root.Dependencies ?? []).Prepend(root))
        {
            if (string.Equals(package.Linkage, SystemLinkage, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            foreach (string file in _licensePatterns.SelectMany(pattern => Directory.EnumerateFiles(package.Directory, pattern)))
            {
                string folder = Path.Combine(staging, LicensesDirectory, package.PackageName);
                Directory.CreateDirectory(folder);
                File.Copy(file, Path.Combine(folder, Path.GetFileName(file)), true);
            }
        }
    }

    private static void CopyStdLicense(string staging)
    {
        string license = LibraryLocator.StdCLicense(LibraryLocator.StdRoot(Environment.GetEnvironmentVariable));
        string folder = Path.Combine(staging, LicensesDirectory, LibraryLocator.StdPackage);
        Directory.CreateDirectory(folder);
        File.Copy(license, Path.Combine(folder, Path.GetFileName(license)), true);
    }

    private static void Archive(string staging, string stem, string target)
    {
        if (target.Contains(WindowsMarker, StringComparison.Ordinal))
        {
            File.Delete(stem + ZipExtension);
            ZipFile.CreateFromDirectory(staging, stem + ZipExtension, CompressionLevel.Optimal, true);
            return;
        }

        using FileStream file = File.Create(stem + TarExtension);
        using var compressed = new GZipStream(file, CompressionLevel.Optimal);
        TarFile.CreateFromDirectory(staging, compressed, true);
    }
}
