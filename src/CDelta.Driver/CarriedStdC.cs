namespace CDelta.Driver;

public sealed record CarriedStdC(IReadOnlyList<string> Sources, IReadOnlyList<string> IncludeDirectories)
{
    public static CarriedStdC Copy(string root, string intermediate)
    {
        string directory = Path.Combine(intermediate, LibraryLocator.StdPackage);
        if (Directory.Exists(directory))
        {
            Directory.Delete(directory, true);
        }

        foreach (string file in LibraryLocator.StdCFiles(root))
        {
            string copy = Path.Combine(directory, Path.GetRelativePath(root, file));
            Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
            File.Copy(file, copy);
        }

        return new CarriedStdC(
            [.. LibraryLocator.StdCSources(root).Select(source => Carried(root, source))],
            [.. LibraryLocator.StdCIncludeDirectories(root).Select(include => Carried(root, include))]);
    }

    private static string Carried(string root, string path) =>
        LibraryLocator.StdPackage + "/" + Path.GetRelativePath(root, path).Replace('\\', '/');
}
