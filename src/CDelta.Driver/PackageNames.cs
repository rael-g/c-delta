using System.Text;

namespace CDelta.Driver;

public static class PackageNames
{
    private const char Replacement = '_';
    private const string Separators = "._-";

    public static bool IsValid(string name) =>
        name.Length > 0 && char.IsAsciiLetter(name[0]) && name.All(IsAllowed);

    public static string? Derive(string stem)
    {
        var text = new StringBuilder();
        foreach (Rune rune in stem.EnumerateRunes())
        {
            text.Append(rune.IsAscii && IsAllowed((char)rune.Value) ? (char)rune.Value : Replacement);
        }

        string name = text.ToString();
        return IsValid(name) ? name : null;
    }

    public static string TypeName(string packageName) =>
        string.Concat(packageName.Split(Separators.ToCharArray(), StringSplitOptions.RemoveEmptyEntries)
            .Select(part => char.ToUpperInvariant(part[0]) + part[1..]));

    private static bool IsAllowed(char c) => char.IsAsciiLetterOrDigit(c) || Separators.Contains(c);
}
