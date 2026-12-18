using CDelta.Diagnostics;
using Microsoft.CodeAnalysis;

namespace CDelta.Frontend.CSharp.Rules;

public static class Descriptors
{
    private const string Category = "CDelta";
    private const string ConstructPlaceholder = "<construct>";
    private const string MemberPlaceholder = "<member>";

    private static readonly Dictionary<DiagnosticCode, DiagnosticDescriptor> _byCode = Build();

    public static IReadOnlyCollection<DiagnosticDescriptor> All => _byCode.Values;

    public static DiagnosticDescriptor For(DiagnosticCode code) => _byCode[code];

    private static Dictionary<DiagnosticCode, DiagnosticDescriptor> Build()
    {
        var result = new Dictionary<DiagnosticCode, DiagnosticDescriptor>();
        foreach (KeyValuePair<DiagnosticCode, string> entry in DiagnosticRegistry.Messages)
        {
            if (entry.Key == DiagnosticCode.CD0015)
            {
                continue;
            }

            string message = entry.Value.Replace("{", "{{").Replace("}", "}}").Replace(ConstructPlaceholder, "{0}").Replace(MemberPlaceholder, "{0}");
            result.Add(
                entry.Key,
                new DiagnosticDescriptor(entry.Key.ToString(), message, message, Category, DiagnosticSeverity.Error, true));
        }

        return result;
    }
}
