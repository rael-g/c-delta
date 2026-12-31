using DiagnosticCode = CDelta.Diagnostics.DiagnosticCode;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace CDelta.Frontend.CSharp.Rules.Checks;

internal sealed class HandleRefRule : SubsetRule
{
    public override DiagnosticCode Code => DiagnosticCode.CD2016;

    public override void Register(AnalysisContext context)
    {
        context.RegisterOperationAction(
            operation =>
            {
                var declarator = (IVariableDeclaratorOperation)operation.Operation;
                IOperation? value = declarator.Initializer?.Value ?? (declarator.Parent as IVariableDeclarationOperation)?.Initializer?.Value;
                if (declarator.Symbol.RefKind != RefKind.None && value is not null && IsThroughHandle(value))
                {
                    Report(operation, value);
                }
            },
            OperationKind.VariableDeclarator);
        context.RegisterOperationAction(
            operation =>
            {
                var assignment = (ISimpleAssignmentOperation)operation.Operation;
                if (assignment.IsRef && IsThroughHandle(assignment.Value))
                {
                    Report(operation, assignment.Value);
                }
            },
            OperationKind.SimpleAssignment);
        context.RegisterOperationAction(
            operation =>
            {
                var argument = (IArgumentOperation)operation.Operation;
                if (argument.Parameter?.RefKind is RefKind.Ref or RefKind.Out && !IsReceiver(argument) && IsThroughHandle(argument.Value))
                {
                    Report(operation, argument.Value);
                }
            },
            OperationKind.Argument);
        context.RegisterOperationAction(
            operation =>
            {
                var returned = (IReturnOperation)operation.Operation;
                if (operation.ContainingSymbol is IMethodSymbol { RefKind: not RefKind.None } && returned.ReturnedValue is { } value && IsThroughHandle(value))
                {
                    Report(operation, value);
                }
            },
            OperationKind.Return);
        context.RegisterOperationAction(
            operation =>
            {
                if (operation.Operation is not IForEachLoopOperation loop)
                {
                    return;
                }

                IOperation collection = loop.Collection is IConversionOperation conversion ? conversion.Operand : loop.Collection;
                if (loop.LoopControlVariable is IVariableDeclaratorOperation { Symbol.RefKind: not RefKind.None } && IsThroughHandle(collection))
                {
                    Report(operation, collection);
                }
            },
            OperationKind.Loop);
    }

    private static bool IsReceiver(IArgumentOperation argument) =>
        argument.Parameter is { Ordinal: 0, ContainingSymbol: IMethodSymbol { IsExtensionMethod: true } }
        && argument.Parent is IInvocationOperation { Syntax: InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax } };

    private static bool IsThroughHandle(IOperation operation) => operation switch
    {
        IParenthesizedOperation parenthesized => IsThroughHandle(parenthesized.Operand),
        IConversionOperation { Conversion.IsIdentity: true } unchanged => IsThroughHandle(unchanged.Operand),
        IConditionalOperation { IsRef: true } choice => IsThroughHandle(choice.WhenTrue) || choice.WhenFalse is not null && IsThroughHandle(choice.WhenFalse),
        IPropertyReferenceOperation property when HandledMembers.IsStub(property.Property) => true,
        IPropertyReferenceOperation { Property.RefKind: not RefKind.None, Instance: { } owner } => IsStored(owner),
        IFieldReferenceOperation { Instance: { } owner } => IsStored(owner),
        IArrayElementReferenceOperation element => IsThroughHandle(element.ArrayReference),
        IInvocationOperation invocation when HandledMembers.IsStub(invocation.TargetMethod) => invocation.TargetMethod.RefKind != RefKind.None,
        IInvocationOperation { TargetMethod.RefKind: not RefKind.None, Instance: { } owner } => IsStored(owner),
        _ => false,
    };

    private static bool IsStored(IOperation owner) => owner.Type is { IsValueType: true } && IsThroughHandle(owner);
}
