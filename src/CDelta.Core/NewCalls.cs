using CDelta.Ir;

namespace CDelta.Core;

public sealed partial class Instantiator
{
    private const string ConstructorSuffix = ".#ctor";

    private void CopyNewCalls(Body body, List<(int Index, SourceSpan Span)> calls)
    {
        var builder = new FunctionBuilder(_destination, body);
        foreach ((int index, SourceSpan span) in calls)
        {
            TypeId type = body.Rvalues[index].Type;
            OperandId zero = builder.Const(Zeros.Of(_destination, type));
            body.Rvalues[index] = body.Rvalues[index] with { Kind = RvalueKind.Use, Callee = CalleeKind.Direct, Type = TypeId.None, A = zero };
            if (ParameterlessConstructor(type) is not { } constructor)
            {
                continue;
            }

            (int block, int position) = FindStatement(body, index);
            Statement statement = body.Statements[body.Blocks[block].Statements[position].Index];
            FunctionId instance = Reach(constructor.Function, constructor.Arguments);
            RecordCall(instance, span);
            var inserted = new List<StatementId>();
            builder.RedirectStatements(inserted);
            builder.SetBlock(new BlockId(block));
            if (statement.Kind == StatementKind.Call)
            {
                LocalId discarded = builder.NewLocal(null, type, LocalKind.Temp, statement.Span);
                statement = statement with { Kind = StatementKind.Assign, Place = builder.LocalPlace(discarded) };
                body.Statements[body.Blocks[block].Statements[position].Index] = statement;
            }

            LocalId self = builder.NewLocal(null, _builder.Pointer(type, TypeFlags.None), LocalKind.Temp, statement.Span);
            builder.Assign(builder.LocalPlace(self), builder.Addr(statement.Place, true), statement.Span);
            builder.CallStatement(builder.CallDirect(instance, [builder.Copy(builder.LocalPlace(self))]), statement.Span);
            builder.RedirectStatements(null);
            body.Blocks[block].Statements.InsertRange(position + 1, inserted);
        }
    }

    private (FunctionId Function, IReadOnlyList<TypeId> Arguments)? ParameterlessConstructor(TypeId type)
    {
        TypeNode node = _destination.Types[type.Index];
        if (node.Kind != TypeKind.Struct)
        {
            return null;
        }

        var mapped = new StructId(node.A);
        IReadOnlyList<TypeId> arguments = _remap.Instances.TryGetValue(mapped, out (StructId Source, IReadOnlyList<TypeId> Arguments) made) ? made.Arguments : [];
        return _remap.Origin(mapped) is { } origin
            && _source.FunctionsByKey.TryGetValue(_source.Text(_source.Structs[origin.Index].Key) + ConstructorSuffix, out FunctionId function)
                ? (function, arguments)
                : null;
    }
}
