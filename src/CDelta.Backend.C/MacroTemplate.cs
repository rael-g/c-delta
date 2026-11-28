using System.Text;

namespace CDelta.Backend.C;

internal static class MacroTemplate
{
    public static string Expand(string template, IReadOnlyList<string> arguments, Func<string, string?> typeArgument)
    {
        var text = new StringBuilder();
        int i = 0;
        while (i < template.Length)
        {
            int close = template[i] == '{' ? template.IndexOf('}', i) : -1;
            if (close < 0)
            {
                text.Append(template[i]);
                i++;
                continue;
            }

            string name = template[(i + 1)..close];
            string? replacement = int.TryParse(name, out int index) && index >= 0 && index < arguments.Count
                ? arguments[index]
                : typeArgument(name);
            text.Append(replacement ?? template[i..(close + 1)]);
            i = close + 1;
        }

        return text.ToString();
    }

    public static IEnumerable<string> Placeholders(string template)
    {
        int i = 0;
        while (i < template.Length)
        {
            int close = template[i] == '{' ? template.IndexOf('}', i) : -1;
            if (close < 0)
            {
                i++;
                continue;
            }

            yield return template[(i + 1)..close];
            i = close + 1;
        }
    }
}
