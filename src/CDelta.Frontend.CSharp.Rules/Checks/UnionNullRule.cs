using DiagnosticCode = CDelta.Diagnostics.DiagnosticCode;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace CDelta.Frontend.CSharp.Rules.Checks;

internal sealed class UnionNullRule : SubsetRule
{
    private const string UnionAttribute = "CDelta.UnionAttribute";
    private const string TestConstruct = "null test of a [Union] value";
    private const string ValueConstruct = "null or default as a [Union] value";

    public override DiagnosticCode Code => DiagnosticCode.CD1000;

    public override void Register(AnalysisContext context)
    {
        context.RegisterOperationAction(
            operation =>
            {
                var binary = (IBinaryOperation)operation.Operation;
                if (binary.OperatorKind is BinaryOperatorKind.Equals or BinaryOperatorKind.NotEquals
                    && (IsUnion(binary.LeftOperand) && IsNull(binary.RightOperand) || IsUnion(binary.RightOperand) && IsNull(binary.LeftOperand)))
                {
                    Report(operation, binary, TestConstruct);
                }
            },
            OperationKind.Binary);
        context.RegisterOperationAction(
            operation =>
            {
                var constant = (IConstantPatternOperation)operation.Operation;
                if (IsUnionType(constant.InputType) && IsNull(constant.Value))
                {
                    Report(operation, Tested(constant), TestConstruct);
                }
            },
            OperationKind.ConstantPattern);
        context.RegisterOperationAction(
            operation =>
            {
                var recursive = (IRecursivePatternOperation)operation.Operation;
                if (IsUnionType(recursive.InputType) && recursive.DeclaredSymbol is null
                    && recursive.PropertySubpatterns.IsEmpty && recursive.DeconstructionSubpatterns.IsEmpty)
                {
                    Report(operation, Tested(recursive), TestConstruct);
                }
            },
            OperationKind.RecursivePattern);
        context.RegisterOperationAction(
            operation => ReportOnUnion(operation, ((ICoalesceOperation)operation.Operation).Value),
            OperationKind.Coalesce);
        context.RegisterOperationAction(
            operation => ReportOnUnion(operation, ((ICoalesceAssignmentOperation)operation.Operation).Target),
            OperationKind.CoalesceAssignment);
        context.RegisterOperationAction(
            operation => ReportOnUnion(operation, ((IConditionalAccessOperation)operation.Operation).Operation),
            OperationKind.ConditionalAccess);
        context.RegisterOperationAction(
            operation =>
            {
                var conversion = (IConversionOperation)operation.Operation;
                if (IsUnionType(conversion.Type) && conversion.Operand is ILiteralOperation && IsNull(conversion.Operand))
                {
                    ReportValue(operation);
                }
            },
            OperationKind.Conversion);
        context.RegisterOperationAction(
            operation =>
            {
                if (IsUnionType(operation.Operation.Type))
                {
                    ReportValue(operation);
                }
            },
            OperationKind.DefaultValue);
    }

    private void ReportValue(OperationAnalysisContext context)
    {
        IOperation value = context.Operation;
        IOperation? consumer = value.Parent;
        while (consumer is IConversionOperation)
        {
            consumer = consumer.Parent;
        }

        bool tested = consumer is IConstantPatternOperation
            || consumer is IBinaryOperation { OperatorKind: BinaryOperatorKind.Equals or BinaryOperatorKind.NotEquals };
        bool omittedArgument = value.IsImplicit && consumer is IArgumentOperation { ArgumentKind: ArgumentKind.DefaultValue };
        if (!tested && !omittedArgument)
        {
            Report(context, value, ValueConstruct);
        }
    }

    private void ReportOnUnion(OperationAnalysisContext context, IOperation tested)
    {
        if (IsUnion(tested))
        {
            Report(context, context.Operation, TestConstruct);
        }
    }

    private static IOperation Tested(IPatternOperation pattern)
    {
        IOperation? enclosing = pattern.Parent;
        while (enclosing is INegatedPatternOperation or IBinaryPatternOperation)
        {
            enclosing = enclosing.Parent;
        }

        return enclosing is IIsPatternOperation test ? test : pattern;
    }

    private static bool IsNull(IOperation operation) =>
        operation.ConstantValue is { HasValue: true, Value: null }
        || operation is IConversionOperation { Operand: var inner } && IsNull(inner);

    private static bool IsUnion(IOperation operation) =>
        IsUnionType(operation.Type)
        || operation is IConversionOperation { IsImplicit: true, Operand: var inner } && IsUnion(inner);

    private static bool IsUnionType(ITypeSymbol? type) =>
        type is { TypeKind: TypeKind.Interface } && type.GetAttributes().Any(attribute => attribute.AttributeClass?.ToDisplayString() == UnionAttribute);
}
