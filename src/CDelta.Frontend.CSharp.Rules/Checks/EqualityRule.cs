using DiagnosticCode = CDelta.Diagnostics.DiagnosticCode;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace CDelta.Frontend.CSharp.Rules.Checks;

internal sealed class EqualityRule : SubsetRule
{
    private const string UnionAttribute = "CDelta.UnionAttribute";
    private const string DelegateConstruct = "equality of two delegates";
    private const string InterfaceConstruct = "equality of two interface values";
    private const string UnionConstruct = "equality of two [Union] values";

    public override DiagnosticCode Code => DiagnosticCode.CD1000;

    public override void Register(AnalysisContext context) =>
        context.RegisterOperationAction(
            operation =>
            {
                var binary = (IBinaryOperation)operation.Operation;
                if (binary.OperatorKind is BinaryOperatorKind.Equals or BinaryOperatorKind.NotEquals
                    && !IsNull(binary.LeftOperand) && !IsNull(binary.RightOperand)
                    && Refused(Unconverted(binary.LeftOperand).Type, Unconverted(binary.RightOperand).Type) is { } construct)
                {
                    Report(operation, binary, construct);
                }
            },
            OperationKind.Binary);

    private static string? Refused(ITypeSymbol? left, ITypeSymbol? right) => (left?.TypeKind, right?.TypeKind) switch
    {
        (TypeKind.Delegate, TypeKind.Delegate) => DelegateConstruct,
        (TypeKind.Interface, TypeKind.Interface) => IsUnion(left!) || IsUnion(right!) ? UnionConstruct : InterfaceConstruct,
        _ => null,
    };

    private static bool IsUnion(ITypeSymbol type) => type.GetAttributes().Any(attribute => attribute.AttributeClass?.ToDisplayString() == UnionAttribute);

    private static bool IsNull(IOperation operation) =>
        operation.ConstantValue is { HasValue: true, Value: null }
        || operation is IDefaultValueOperation { Type.IsReferenceType: true }
        || operation is IConversionOperation { Operand: var inner } && IsNull(inner);

    private static IOperation Unconverted(IOperation operation) =>
        operation is IConversionOperation { IsImplicit: true, Operand: { Type.TypeKind: TypeKind.Delegate or TypeKind.Interface } inner }
            ? Unconverted(inner)
            : operation;
}
