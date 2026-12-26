using DiagnosticCode = CDelta.Diagnostics.DiagnosticCode;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace CDelta.Frontend.CSharp.Rules.Checks;

internal sealed class UnionDesignationRule : SubsetRule
{
    public override DiagnosticCode Code => DiagnosticCode.CD5001;

    public override void Register(AnalysisContext context) =>
        context.RegisterOperationAction(
            operation =>
            {
                var pattern = (IPatternOperation)operation.Operation;
                (ITypeSymbol? matched, ISymbol? designation) = pattern switch
                {
                    IDeclarationPatternOperation declaration => (declaration.MatchedType, declaration.DeclaredSymbol),
                    IRecursivePatternOperation recursive => (recursive.MatchedType, recursive.DeclaredSymbol),
                    _ => (null, null),
                };
                if (designation is not null && UnionRule.IsUnion(pattern.InputType) && matched is { TypeKind: Microsoft.CodeAnalysis.TypeKind.Interface }
                    && !SymbolEqualityComparer.Default.Equals(matched, pattern.InputType))
                {
                    Report(operation, pattern);
                }
            },
            OperationKind.DeclarationPattern,
            OperationKind.RecursivePattern);
}
