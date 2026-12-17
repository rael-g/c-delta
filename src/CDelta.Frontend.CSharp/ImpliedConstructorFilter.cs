using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CDelta.Frontend.CSharp;

public static class ImpliedConstructorFilter
{
    private const string InitializersNeedConstructor = "CS8983";

    public static bool Reports(CSharpCompilation compilation, Diagnostic diagnostic)
    {
        if (diagnostic.Id != InitializersNeedConstructor || diagnostic.Location.SourceTree is not { } tree)
        {
            return true;
        }

        SemanticModel model = compilation.GetSemanticModel(tree);
        if (tree.GetRoot().FindNode(diagnostic.Location.SourceSpan).FirstAncestorOrSelf<StructDeclarationSyntax>() is not { } declaration
            || model.GetDeclaredSymbol(declaration) is not INamedTypeSymbol type)
        {
            return true;
        }

        foreach (IFieldSymbol field in type.GetMembers().OfType<IFieldSymbol>())
        {
            if (field.IsStatic || field.IsConst || field.IsImplicitlyDeclared)
            {
                continue;
            }

            foreach (SyntaxReference reference in field.DeclaringSyntaxReferences)
            {
                if (reference.GetSyntax() is VariableDeclaratorSyntax { Initializer: not null }
                    && !(FixedArrays.HoldsElements(field) && FixedArrays.LengthOf(field, syntaxTree => compilation.GetSemanticModel(syntaxTree)) != FixedArrays.NotConstant))
                {
                    return true;
                }
            }
        }

        return false;
    }
}
