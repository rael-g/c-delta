using Microsoft.CodeAnalysis;

namespace CDelta.Frontend.CSharp.Rules.Checks;

internal static class RoslynRejection
{
    public static bool Rejects(IOperation operation)
    {
        for (IOperation? current = operation; current is not null; current = current.Parent)
        {
            if (current.Kind == OperationKind.Invalid || current.Type is IErrorTypeSymbol)
            {
                return true;
            }
        }

        return false;
    }
}
