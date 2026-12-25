namespace CDelta.Toolchain;

public sealed record ImportDirectories(IReadOnlyList<string> System, IReadOnlyList<string> Builtin)
{
    public static ImportDirectories Of(IToolchainProvider provider, string target)
    {
        IReadOnlyList<string> builtin = provider.BuiltinIncludeDirectories(target);
        HashSet<string> own = [.. builtin.Select(Path.GetFullPath)];
        return new([.. provider.SystemIncludeDirectories(target).Where(directory => !own.Contains(Path.GetFullPath(directory)))], builtin);
    }
}
