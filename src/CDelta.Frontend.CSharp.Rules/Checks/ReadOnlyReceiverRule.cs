using DiagnosticCode = CDelta.Diagnostics.DiagnosticCode;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace CDelta.Frontend.CSharp.Rules.Checks;

internal sealed class ReadOnlyReceiverRule : SubsetRule
{
    private const string IndexerName = "this[]";

    public override DiagnosticCode Code => DiagnosticCode.CD2013;

    public override void Register(AnalysisContext context)
    {
        context.RegisterOperationAction(CheckInvocation, OperationKind.Invocation);
        context.RegisterOperationAction(CheckProperty, OperationKind.PropertyReference);
        context.RegisterOperationAction(CheckSubscription, OperationKind.EventAssignment);
    }

    private void CheckSubscription(OperationAnalysisContext context)
    {
        var subscription = (IEventAssignmentOperation)context.Operation;
        var reference = (IEventReferenceOperation)subscription.EventReference;
        IMethodSymbol? accessor = subscription.Adds ? reference.Event.AddMethod : reference.Event.RemoveMethod;
        if (reference.Instance is { } receiver && accessor is not null && IsMutating(accessor) && IsCopied(receiver, context.ContainingSymbol))
        {
            Report(context, subscription, reference.Event.Name);
        }
    }

    private void CheckInvocation(OperationAnalysisContext context)
    {
        var invocation = (IInvocationOperation)context.Operation;
        if (invocation.Instance is { } receiver && IsMutating(invocation.TargetMethod) && IsCopied(receiver, context.ContainingSymbol))
        {
            Report(context, invocation, invocation.TargetMethod.Name);
        }
    }

    private void CheckProperty(OperationAnalysisContext context)
    {
        var reference = (IPropertyReferenceOperation)context.Operation;
        if (reference.Instance is not { } receiver || !IsCopied(receiver, context.ContainingSymbol))
        {
            return;
        }

        (bool reads, bool writes) = Access(reference);
        IPropertySymbol property = reference.Property;
        bool mutating = reads && property.GetMethod is { } getter && IsMutating(getter)
            || writes && property.SetMethod is { } setter && IsMutating(setter);
        if (mutating)
        {
            Report(context, reference, property.IsIndexer ? IndexerName : property.Name);
        }
    }

    private static (bool Reads, bool Writes) Access(IOperation reference) => reference.Parent switch
    {
        ISimpleAssignmentOperation assignment when assignment.Target == reference => (false, true),
        ICompoundAssignmentOperation compound when compound.Target == reference => (true, true),
        IIncrementOrDecrementOperation step when step.Target == reference => (true, true),
        _ => (true, false),
    };

    private static bool IsMutating(IMethodSymbol method) =>
        method is { IsStatic: false, IsReadOnly: false, ContainingType: { TypeKind: TypeKind.Struct, IsReadOnly: false } };

    internal static bool IsCopied(IOperation receiver, ISymbol containing)
    {
        while (true)
        {
            switch (receiver)
            {
                case IParenthesizedOperation parenthesized:
                    receiver = parenthesized.Operand;
                    break;
                case IConversionOperation { IsImplicit: true, Conversion.IsIdentity: true } conversion:
                    receiver = conversion.Operand;
                    break;
                case IFieldReferenceOperation { Field.IsReadOnly: true } field:
                    return !AssignableIn(field.Field, containing);
                case IFieldReferenceOperation { Instance: { Type.TypeKind: TypeKind.Struct } instance }:
                    receiver = instance;
                    break;
                case IInstanceReferenceOperation { ReferenceKind: InstanceReferenceKind.ContainingTypeInstance, Type.TypeKind: TypeKind.Struct }:
                    return IsReadOnlyThis(containing);
                case IParameterReferenceOperation parameter:
                    return parameter.Parameter.RefKind is RefKind.In or RefKind.RefReadOnlyParameter;
                case ILocalReferenceOperation local:
                    return local.Local.RefKind == RefKind.RefReadOnly;
                case IInvocationOperation invocation:
                    return invocation.TargetMethod.RefKind == RefKind.RefReadOnly;
                case IPropertyReferenceOperation property:
                    return property.Property.RefKind == RefKind.RefReadOnly;
                default:
                    return false;
            }
        }
    }

    private static bool AssignableIn(IFieldSymbol field, ISymbol containing)
    {
        var constructor = EnclosingMember(containing) as IMethodSymbol;
        return constructor is { MethodKind: MethodKind.Constructor or MethodKind.StaticConstructor } or { IsInitOnly: true }
            && constructor.IsStatic == field.IsStatic
            && SymbolEqualityComparer.Default.Equals(constructor.ContainingType, field.ContainingType);
    }

    private static bool IsReadOnlyThis(ISymbol containing) =>
        EnclosingMember(containing) is IMethodSymbol { MethodKind: not MethodKind.Constructor, IsInitOnly: false } member
        && (member.IsReadOnly || member.ContainingType.IsReadOnly);

    private static ISymbol? EnclosingMember(ISymbol? symbol)
    {
        while (symbol is IMethodSymbol { MethodKind: MethodKind.AnonymousFunction or MethodKind.LocalFunction })
        {
            symbol = symbol.ContainingSymbol;
        }

        return symbol;
    }
}
