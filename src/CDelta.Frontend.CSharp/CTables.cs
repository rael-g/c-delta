using Microsoft.CodeAnalysis;

namespace CDelta.Frontend.CSharp;

internal enum CTableForm
{
    Self,
    Context,
    Object,
    ContextField,
}

internal sealed record CTableInfo(INamedTypeSymbol Contract, ITypeSymbol Table, CTableForm Form, INamedTypeSymbol Bridge)
{
    public bool CarriesPrefix => Form != CTableForm.Context;
}

internal static class CTables
{
    public const string AttributeName = "CDelta.CTableAttribute";
    public const string PrefixField = "cd_table";
    public const string OfMethod = "Of";

    private const int ConstructorArguments = 3;

    public static CTableInfo? Of(ITypeSymbol? type)
    {
        if (type is not INamedTypeSymbol { TypeKind: Microsoft.CodeAnalysis.TypeKind.Interface } contract)
        {
            return null;
        }

        foreach (AttributeData attribute in contract.OriginalDefinition.GetAttributes())
        {
            if (attribute.AttributeClass?.ToDisplayString() == AttributeName
                && attribute.ConstructorArguments is { Length: ConstructorArguments } arguments
                && arguments[0].Value is ITypeSymbol table
                && arguments[1].Value is int form
                && arguments[2].Value is INamedTypeSymbol bridge)
            {
                return new CTableInfo(contract, table, (CTableForm)form, bridge);
            }
        }

        return null;
    }

    public static CTableInfo? PrefixOf(INamedTypeSymbol type)
    {
        if (type.TypeKind != Microsoft.CodeAnalysis.TypeKind.Struct)
        {
            return null;
        }

        foreach (INamedTypeSymbol contract in type.OriginalDefinition.AllInterfaces)
        {
            if (Of(contract) is { CarriesPrefix: true } info)
            {
                return info;
            }
        }

        return null;
    }

    public static IMethodSymbol? BridgeMethod(CTableInfo info, IMethodSymbol target)
    {
        foreach (IMethodSymbol candidate in info.Bridge.GetMembers(target.Name).OfType<IMethodSymbol>())
        {
            if (candidate.IsStatic && candidate.Parameters.Length == target.OriginalDefinition.Parameters.Length + 1)
            {
                bool same = true;
                for (int i = 0; i < target.Parameters.Length && same; i++)
                {
                    same = SymbolEqualityComparer.Default.Equals(candidate.Parameters[i + 1].Type, target.OriginalDefinition.Parameters[i].Type);
                }

                if (same)
                {
                    return candidate;
                }
            }
        }

        return null;
    }

    public static ulong ImplementedMask(CTableInfo info, ITypeSymbol concrete)
    {
        ulong mask = 0;
        int bit = 0;
        foreach (IMethodSymbol method in info.Contract.OriginalDefinition.GetMembers().OfType<IMethodSymbol>())
        {
            if (method.IsStatic || method.MethodKind != MethodKind.Ordinary)
            {
                continue;
            }

            ISymbol? implementation = concrete.FindImplementationForInterfaceMember(method);
            if (implementation is not null && !SymbolEqualityComparer.Default.Equals(implementation.ContainingType, info.Contract.OriginalDefinition))
            {
                mask |= 1UL << bit;
            }

            bit++;
        }

        return mask;
    }
}
