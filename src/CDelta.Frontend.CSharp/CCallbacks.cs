using Microsoft.CodeAnalysis;

namespace CDelta.Frontend.CSharp;

internal static class CCallbacks
{
    private const string AttributeName = "CDelta.CCallbackAttribute";
    private const int TrampolineArguments = 2;

    public static IMethodSymbol? TrampolineOf(INamedTypeSymbol delegateType)
    {
        foreach (AttributeData attribute in delegateType.OriginalDefinition.GetAttributes())
        {
            if (attribute.AttributeClass?.ToDisplayString() == AttributeName
                && attribute.ConstructorArguments is { Length: TrampolineArguments } arguments
                && arguments[0].Value is INamedTypeSymbol projection
                && arguments[1].Value is string name)
            {
                return projection.GetMembers(name).OfType<IMethodSymbol>().SingleOrDefault();
            }
        }

        return null;
    }
}
