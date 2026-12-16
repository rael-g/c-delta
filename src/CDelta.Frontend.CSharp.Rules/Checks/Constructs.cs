using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace CDelta.Frontend.CSharp.Rules.Checks;

internal static class Constructs
{
    private static readonly Dictionary<SyntaxKind, string> _syntaxNames = new()
    {
        [SyntaxKind.LockStatement] = "lock statement",
        [SyntaxKind.PrimaryConstructorBaseType] = "primary constructor",
        [SyntaxKind.FieldDeclaration] = "field declaration",
    };

    private static readonly Dictionary<OperationKind, string> _operationNames = new()
    {
        [OperationKind.FieldInitializer] = "field initializer",
        [OperationKind.PropertyInitializer] = "property initializer",
        [OperationKind.ParameterInitializer] = "parameter initializer",
        [OperationKind.Lock] = "lock statement",
    };

    public static string Name(SyntaxKind kind) =>
        _syntaxNames.TryGetValue(kind, out string? known) ? known : Words(kind.ToString());

    public static string Name(OperationKind kind) =>
        _operationNames.TryGetValue(kind, out string? known) ? known : Words(kind.ToString());

    private static string Words(string name)
    {
        var words = new StringBuilder();
        foreach (char letter in name)
        {
            if (char.IsUpper(letter) && words.Length > 0)
            {
                words.Append(' ');
            }

            words.Append(char.ToLowerInvariant(letter));
        }

        return words.ToString();
    }
}
