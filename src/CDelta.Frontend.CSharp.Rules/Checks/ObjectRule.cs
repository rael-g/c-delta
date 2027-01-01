using DiagnosticCode = CDelta.Diagnostics.DiagnosticCode;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace CDelta.Frontend.CSharp.Rules.Checks;

internal sealed class ObjectRule : SubsetRule
{
    public override DiagnosticCode Code => DiagnosticCode.CD1017;

    public override void Register(AnalysisContext context)
    {
        context.RegisterSyntaxNodeAction(
            node =>
            {
                if (node.Node is PredefinedTypeSyntax predefined
                    && predefined.Keyword.IsKind(SyntaxKind.ObjectKeyword)
                    && !IsParameterOfObjectEquals(node.SemanticModel, predefined))
                {
                    Report(node, node.Node);
                }
            },
            SyntaxKind.PredefinedType);
        context.RegisterOperationAction(
            operation =>
            {
                var conversion = (Microsoft.CodeAnalysis.Operations.IConversionOperation)operation.Operation;
                if (!Microsoft.CodeAnalysis.CSharp.CSharpExtensions.GetConversion(conversion).IsBoxing)
                {
                    return;
                }

                if (conversion.Type is { TypeKind: Microsoft.CodeAnalysis.TypeKind.Interface } contract)
                {
                    if (!contract.GetAttributes().Any(attribute => attribute.AttributeClass?.ToDisplayString() == "CDelta.UnionAttribute"))
                    {
                        operation.ReportDiagnostic(Microsoft.CodeAnalysis.Diagnostic.Create(Descriptors.For(DiagnosticCode.CD5001), conversion.Syntax.GetLocation()));
                    }

                    return;
                }

                Report(operation, conversion);
            },
            OperationKind.Conversion);
        context.RegisterOperationAction(
            operation =>
            {
                IMethodSymbol target = operation.Operation switch
                {
                    Microsoft.CodeAnalysis.Operations.IInvocationOperation invocation => invocation.TargetMethod,
                    Microsoft.CodeAnalysis.Operations.IMethodReferenceOperation reference => reference.Method,
                    _ => null!,
                };
                if (IsObjectMember(target) || IsObjectEquals(target))
                {
                    Report(operation, operation.Operation);
                }
            },
            OperationKind.Invocation,
            OperationKind.MethodReference);
    }

    internal static bool IsObjectEquals(ISymbol? method) =>
        method is IMethodSymbol { Name: "Equals", IsOverride: true, ContainingType.TypeKind: Microsoft.CodeAnalysis.TypeKind.Struct, Parameters.Length: 1 } equals
        && equals.Parameters[0].Type.SpecialType == SpecialType.System_Object;

    private static bool IsParameterOfObjectEquals(SemanticModel model, SyntaxNode type) =>
        type.Parent is ParameterSyntax { Parent.Parent: MethodDeclarationSyntax method } && IsObjectEquals(model.GetDeclaredSymbol(method));

    private static bool IsObjectMember(IMethodSymbol method) =>
        method.ContainingType.SpecialType is SpecialType.System_Object or SpecialType.System_ValueType
        || method is { Name: "ToString", IsImplicitlyDeclared: true, ContainingType.IsRecord: true };
}
