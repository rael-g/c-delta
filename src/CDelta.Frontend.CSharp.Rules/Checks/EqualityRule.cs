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

    public override void Register(AnalysisContext context)
    {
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
        context.RegisterOperationAction(
            operation =>
            {
                var tuple = (ITupleBinaryOperation)operation.Operation;
                foreach (string construct in RefusedElements(SideOf(tuple.LeftOperand), SideOf(tuple.RightOperand)).Distinct())
                {
                    Report(operation, tuple, construct);
                }
            },
            OperationKind.TupleBinary);
    }

    private static IEnumerable<string> RefusedElements(Side left, Side right)
    {
        if (left.IsAbsent || right.IsAbsent)
        {
            yield break;
        }

        if (left.Count is { } count && right.Count == count)
        {
            for (int i = 0; i < count; i++)
            {
                foreach (string construct in RefusedElements(left.Element(i), right.Element(i)))
                {
                    yield return construct;
                }
            }
        }
        else if (Refused(Underlying(left.Type), Underlying(right.Type)) is { } refused)
        {
            yield return refused;
        }
    }

    private static ITypeSymbol? Underlying(ITypeSymbol? type) =>
        type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } nullable ? nullable.TypeArguments[0] : type;

    private static IOperation Source(IOperation operation) =>
        operation is IConversionOperation conversion ? Source(conversion.Operand) : operation;

    private static Side SideOf(IOperation operation)
    {
        IOperation source = Source(operation);
        return new Side(source, source.Type);
    }

    private readonly struct Side(IOperation? source, ITypeSymbol? type)
    {
        public ITypeSymbol? Type => type;

        public bool IsAbsent =>
            source is { ConstantValue: { HasValue: true, Value: null } }
            || source is IDefaultValueOperation && type?.IsReferenceType == true;

        public int? Count => source is ITupleOperation literal
            ? literal.Elements.Length
            : Underlying(type) is INamedTypeSymbol { IsTupleType: true } tuple ? tuple.TupleElements.Length : null;

        public Side Element(int index) => source is ITupleOperation literal
            ? SideOf(literal.Elements[index])
            : new Side(source as IDefaultValueOperation, ((INamedTypeSymbol)Underlying(type)!).TupleElements[index].Type);
    }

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
