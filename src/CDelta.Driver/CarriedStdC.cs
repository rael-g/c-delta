namespace CDelta.Driver;

public sealed record CarriedStdC(IReadOnlyList<string> Sources, IReadOnlyList<string> IncludeDirectories, string Header, IReadOnlyList<string> Callers)
{
    public static CarriedStdC Copy(StdC std, string intermediate, string header, IReadOnlyList<string> callers)
    {
        string directory = Path.Combine(intermediate, LibraryLocator.StdPackage);
        if (Directory.Exists(directory))
        {
            Directory.Delete(directory, true);
        }

        foreach (string file in std.Files)
        {
            string copy = Path.Combine(intermediate, std.Carried(file));
            Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
            File.Copy(file, copy, true);
        }

        return new CarriedStdC(
            [.. std.Sources.Select(std.Carried)],
            [.. std.IncludeDirectories.Select(std.Carried)],
            header,
            callers);
    }
}
