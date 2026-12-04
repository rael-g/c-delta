using CDelta.Ir;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace CDelta.Frontend.CSharp;

internal sealed partial class BodyLowerer
{
    private const string EqualityComparerType = "System.Collections.Generic.EqualityComparer<T>";

    internal static bool IsEqualityComparer(INamedTypeSymbol? type) => type?.OriginalDefinition.ToDisplayString() == EqualityComparerType;

    private bool TryLowerEqualityOperation(IOperation operation, out OperandId? value)
    {
        value = null;
        switch (operation)
        {
            case IPropertyReferenceOperation { Property.Name: "Default" } property when IsEqualityComparer(property.Property.ContainingType):
                TypeId comparer = frontend.Types.Map(property.Type!, property.Syntax.GetLocation());
                value = Emit(comparer, _f.Aggregate(comparer, []), SpanOf(property));
                return true;
            case IInvocationOperation { TargetMethod.Name: "Equals" } invocation when IsEqualityComparer(invocation.TargetMethod.ContainingType):
                SourceSpan span = SpanOf(invocation);
                OperandId left = Snapshot(LowerValue(invocation.Arguments[0].Value), span);
                OperandId right = Snapshot(LowerValue(invocation.Arguments[1].Value), span);
                value = Emit(_builder.Primitive(CDelta.Ir.TypeKind.Bool), _f.Intrinsic(IrTyper.ValueEqlIntrinsic, [left, right]), span);
                return true;
            case IInvocationOperation { TargetMethod.Name: "GetHashCode" } hashing when IsEqualityComparer(hashing.TargetMethod.ContainingType):
                SourceSpan at = SpanOf(hashing);
                OperandId hashed = Snapshot(LowerValue(hashing.Arguments[0].Value), at);
                value = Emit(_builder.Primitive(CDelta.Ir.TypeKind.I32), _f.Intrinsic(IrTyper.ValueHashIntrinsic, [hashed]), at);
                return true;
            default:
                return false;
        }
    }
}
