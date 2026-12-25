using System.Security.Cryptography;
using System.Text;

namespace CDelta.Driver;

public static class StdCRename
{
    public const string UnitDefine = "CDELTA_STD_C";
    private const int HashDigits = 8;
    private const char Separator = '_';

    public static string Prefix(string packageName)
    {
        string name = new([.. packageName.Select(c => char.IsAsciiLetterOrDigit(c) ? c : Separator)]);
        string hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(packageName)))[..HashDigits];
        return name + Separator + hash + Separator;
    }

    public static string Header(string prefix, IReadOnlyList<string> names, IReadOnlySet<string> called)
    {
        var text = new StringBuilder();
        Define(text, prefix, names.Where(called.Contains));
        text.Append("#ifdef ").Append(UnitDefine).Append('\n');
        Define(text, prefix, names.Where(name => !called.Contains(name)));
        text.Append("#endif\n");
        return text.ToString();
    }

    private static void Define(StringBuilder text, string prefix, IEnumerable<string> names)
    {
        foreach (string name in names)
        {
            text.Append("#define ").Append(name).Append(' ').Append(prefix).Append(name).Append('\n');
        }
    }
}
