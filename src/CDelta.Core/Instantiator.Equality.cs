using CDelta.Diagnostics;
using CDelta.Ir;

namespace CDelta.Core;

public sealed partial class Instantiator
{
    private const string EquatableKey = Module.CorelibPackage + Module.PackageSeparator + "System.IEquatable`1";
    private const string EqualsMethod = "Equals";
    private const int AddressWords = 2;
    private const string ClosureWordsName = "cdelta.ClosureWords";

    private TypeId? _closureWords;

    private readonly Dictionary<TypeId, FunctionId> _equalities = [];

    private FunctionId Equality(TypeId type, SourceSpan span)
    {
        if (_equalities.TryGetValue(type, out FunctionId existing))
        {
            return existing;
        }

        string key = "synthetic:eql<" + IrPrinter.TypeText(_destination, type) + ">";
        List<ParamDecl> parameters = [new(_destination.Intern("a"), type, ParamMode.Value), new(_destination.Intern("b"), type, ParamMode.Value)];
        TypeId boolean = _builder.Primitive(TypeKind.Bool);
        FunctionId id = _builder.DeclareFunction(key, key, SourceSpan.None, Origin.Synthetic, parameters, false, boolean, CallConv.Default, LinkageKind.Internal, null, []);
        _equalities.Add(type, id);

        var body = new Body();
        var builder = new FunctionBuilder(_destination, body);
        LocalId left = builder.NewLocal("a", type, LocalKind.Param, SourceSpan.None);
        LocalId right = builder.NewLocal("b", type, LocalKind.Param, SourceSpan.None);
        BlockId entry = builder.NewBlock();
        BlockId different = builder.NewBlock();
        builder.SetBlock(different);
        builder.Return(builder.Const(_builder.BoolConstant(boolean, false)), SourceSpan.None);
        builder.SetBlock(entry);
        var comparison = new Comparison(this, body, builder, different, span);
        if (FindEquatable(type) is { } equals)
        {
            comparison.CallEquals(equals, builder.LocalPlace(left), builder.LocalPlace(right));
        }
        else
        {
            comparison.Parts(builder.LocalPlace(left), builder.LocalPlace(right), type);
        }

        builder.Return(builder.Const(_builder.BoolConstant(boolean, true)), SourceSpan.None);
        _destination.Bodies[id.Index] = body;
        return id;
    }

    private (ImplDecl Impl, Dictionary<int, TypeId> Bindings)? FindEquatable(TypeId type) => FindImpl(type, EquatableKey);

    private (ImplDecl Impl, Dictionary<int, TypeId> Bindings)? FindImpl(TypeId type, string contractKey)
    {
        if (_destination.Types[type.Index].Kind != TypeKind.Struct)
        {
            return null;
        }

        Impls();
        foreach (ImplDecl impl in _source.Impls)
        {
            TypeNode contract = _source.Types[impl.Interface.Index];
            if (_source.Text(_source.Interfaces[contract.A].Key) != contractKey || IsGenerated(impl))
            {
                continue;
            }

            var bindings = new Dictionary<int, TypeId>();
            if (HasParam(impl.Type))
            {
                TypeNode pattern = _source.Types[impl.Type.Index];
                if (pattern.Kind != TypeKind.Struct
                    || !_remap.Instances.TryGetValue(new StructId(_destination.Types[type.Index].A), out (StructId Source, IReadOnlyList<TypeId> Arguments) origin)
                    || pattern.A != origin.Source.Index
                    || !IrTypes.StructTypeArgs(_source, pattern).Select((argument, index) => Unify(new TypeId(argument), origin.Arguments[index], bindings)).All(matched => matched))
                {
                    continue;
                }
            }

            Dictionary<int, TypeId>? saved = _remap.Bindings;
            _remap.Bindings = bindings;
            bool matches = _remap.Type(impl.Type) == type && _remap.Type(new TypeId(IrTypes.StructTypeArgs(_source, contract)[0])) == type;
            _remap.Bindings = saved;
            if (matches)
            {
                return (impl, bindings);
            }
        }

        return null;
    }

    private bool IsGenerated(ImplDecl impl) =>
        Enumerable.Range(impl.Methods.Start, impl.Methods.Count)
            .Select(index => _source.ImplMethods[index])
            .Any(method => _source.Text(method.Name) == EqualsMethod && _source.Functions[method.Function.Index].Origin.Kind == OriginKind.Synthetic);

    private void RefuseOverlap(StructId id, SourceSpan span)
    {
        StructDecl declaration = _destination.Structs[id.Index];
        if (declaration.Layout != StructLayoutKind.Explicit)
        {
            return;
        }

        var layouts = new TypeLayouts(_destination, _facts!.Target);
        var ranges = Enumerable.Range(declaration.Fields.Start, declaration.Fields.Count)
            .Select(index => _destination.Fields[index])
            .Select(field => (field.Offset, End: field.Offset + layouts.Of(field.Type).Size))
            .OrderBy(range => range.Offset)
            .ToList();
        if (ranges.Zip(ranges.Skip(1)).Any(pair => pair.Second.Offset < pair.First.End))
        {
            Refuse(DiagnosticCode.CD5009, span);
        }
    }

    private void Refuse(DiagnosticCode code, SourceSpan span)
    {
        string path = span.IsNone ? _source.Name : _source.Sources[span.File.Index].FullPath;
        _diagnostics.Add(code, new Location(path, span.Line, span.Column));
    }

    private OperandId Word(FunctionBuilder builder, PlaceId place, int index)
    {
        TypeId words = _builder.ArrayOf(_builder.Primitive(TypeKind.USize), AddressWords);
        PlaceId reinterpreted = Reinterpret(builder, place, words);
        TypeId position = _builder.Primitive(TypeKind.I32);
        OperandId at = builder.Const(_builder.IntConstant(position, index));
        return builder.Copy(builder.Project(reinterpreted, ProjectionKind.Index, at.Index));
    }

    private PlaceId ContextWord(FunctionBuilder builder, PlaceId place)
    {
        if (_closureWords is not { } words)
        {
            TypeId address = _builder.Primitive(TypeKind.USize);
            FieldDecl Field(string name, TypeId type) => new(_destination.Intern(name), type, IdRange.Empty, FieldDecl.NoBits, FieldDecl.NoOffset, FieldDecl.NoBitOffset);
            StructId declared = _builder.DeclareStruct(ClosureWordsName, ClosureWordsName, SourceSpan.None, Origin.Synthetic, [Field("fn", address), Field("ctx", address), Field("word", _builder.Primitive(TypeKind.U64))], StructLayoutKind.C, 0, 0, []);
            words = _builder.StructType(declared, []);
            _closureWords = words;
        }

        return builder.Project(Reinterpret(builder, place, words), ProjectionKind.Field, AddressWords);
    }

    private PlaceId Reinterpret(FunctionBuilder builder, PlaceId place, TypeId target)
    {
        TypeId source = IrTyper.OfPlace(_destination, builder.Body, place);
        TypeId from = _builder.Pointer(source, TypeFlags.None);
        LocalId address = builder.NewLocal(null, from, LocalKind.Temp, SourceSpan.None);
        builder.Assign(builder.LocalPlace(address), builder.Addr(place, true), SourceSpan.None);
        TypeId to = _builder.Pointer(target, TypeFlags.None);
        LocalId viewed = builder.NewLocal(null, to, LocalKind.Temp, SourceSpan.None);
        builder.Assign(builder.LocalPlace(viewed), builder.Cast(CastKind.PtrPtr, ArithMode.Default, builder.Copy(builder.LocalPlace(address)), to), SourceSpan.None);
        return builder.DerefPlace(viewed);
    }

    private sealed class Comparison(Instantiator owner, Body body, FunctionBuilder builder, BlockId different, SourceSpan span)
    {
        private Module Module => owner._destination;

        public void CallEquals((ImplDecl Impl, Dictionary<int, TypeId> Bindings) equals, PlaceId left, PlaceId right)
        {
            FunctionId target = owner.ReachImplMethod(equals.Impl, equals.Bindings, EqualsMethod);
            TypeId receiver = Module.Params[Module.Functions[target.Index].Params.Start].Type;
            bool mutable = !Module.Types[receiver.Index].Flags.HasFlag(TypeFlags.Const);
            OperandId address = Emit(receiver, builder.Addr(left, mutable));
            Require(Emit(Boolean, builder.CallDirect(target, [address, builder.Copy(right)])));
        }

        public void Parts(PlaceId left, PlaceId right, TypeId type)
        {
            TypeNode node = Module.Types[type.Index];
            switch (node.Kind)
            {
                case TypeKind.Struct:
                    owner.RefuseOverlap(new StructId(node.A), span);
                    StructDecl declaration = Module.Structs[node.A];
                    for (int i = 0; i < declaration.Fields.Count; i++)
                    {
                        Value(builder.Project(left, ProjectionKind.Field, i), builder.Project(right, ProjectionKind.Field, i), IrSubstitution.FieldType(Module, node, i));
                    }

                    break;
                case TypeKind.Array:
                    Elements(left, right, new TypeId(node.A), node.B);
                    break;
                case TypeKind.Slice when node.Flags.HasFlag(TypeFlags.Text):
                    Require(Emit(Boolean, builder.Intrinsic(IrTyper.TextEqlIntrinsic, [builder.Copy(left), builder.Copy(right)])));
                    break;
                case TypeKind.Slice:
                    TypeId size = owner._builder.Primitive(TypeKind.I32);
                    Same(Emit(size, builder.Len(left)), Emit(size, builder.Len(right)));
                    TypeId pointer = owner._builder.Pointer(new TypeId(node.A), node.Flags & TypeFlags.Const);
                    Same(
                        Emit(pointer, builder.Cast(CastKind.SlicePtr, ArithMode.Default, builder.Copy(left), pointer)),
                        Emit(pointer, builder.Cast(CastKind.SlicePtr, ArithMode.Default, builder.Copy(right), pointer)));
                    break;
                case TypeKind.Optional:
                    Payloads(left, right, new TypeId(node.A), false);
                    break;
                case TypeKind.Result:
                    Payloads(left, right, new TypeId(node.A), true);
                    break;
                case TypeKind.Union:
                    Members(left, right, Module.Unions[node.A]);
                    break;
                case TypeKind.Dyn or TypeKind.Closure:
                    TypeId word = owner._builder.Primitive(TypeKind.USize);
                    for (int i = 0; i < AddressWords; i++)
                    {
                        Same(Emit(word, builder.Use(Word(left, i))), Emit(word, builder.Use(Word(right, i))));
                    }

                    if (node.Kind == TypeKind.Closure)
                    {
                        TypeId generation = owner._builder.Primitive(TypeKind.U64);
                        Same(Emit(generation, builder.Use(builder.Copy(owner.ContextWord(builder, left)))), Emit(generation, builder.Use(builder.Copy(owner.ContextWord(builder, right)))));
                    }

                    break;
                case TypeKind.Opaque:
                    throw new InvalidOperationException("no equality is defined for " + IrPrinter.TypeText(Module, type));
                default:
                    Same(builder.Copy(left), builder.Copy(right));
                    break;
            }
        }

        private OperandId Word(PlaceId place, int index) => owner.Word(builder, place, index);

        private TypeId Boolean => owner._builder.Primitive(TypeKind.Bool);

        private void Value(PlaceId left, PlaceId right, TypeId type)
        {
            if (Module.Types[type.Index].Kind is TypeKind.Struct or TypeKind.Union)
            {
                FunctionId nested = owner.Equality(type, span);
                Require(Emit(Boolean, builder.CallDirect(nested, [builder.Copy(left), builder.Copy(right)])));
                return;
            }

            Parts(left, right, type);
        }

        private OperandId Emit(TypeId type, RvalueId rvalue)
        {
            LocalId local = builder.NewLocal(null, type, LocalKind.Temp, SourceSpan.None);
            builder.Assign(builder.LocalPlace(local), rvalue, SourceSpan.None);
            return builder.Copy(builder.LocalPlace(local));
        }

        private void Require(OperandId condition)
        {
            BlockId next = builder.NewBlock();
            builder.Branch(condition, next, different, SourceSpan.None);
            builder.SetBlock(next);
        }

        private void Same(OperandId left, OperandId right) =>
            Require(Emit(Boolean, builder.Binop(BinOp.Eq, ArithMode.Default, left, right)));

        private void Elements(PlaceId left, PlaceId right, TypeId element, int length)
        {
            TypeId index = owner._builder.Primitive(TypeKind.I32);
            LocalId position = builder.NewLocal(null, index, LocalKind.Temp, SourceSpan.None);
            builder.Assign(builder.LocalPlace(position), builder.Use(builder.Const(owner._builder.IntConstant(index, 0))), SourceSpan.None);
            BlockId test = builder.NewBlock();
            BlockId step = builder.NewBlock();
            BlockId done = builder.NewBlock();
            builder.Goto(test, SourceSpan.None);
            builder.SetBlock(test);
            OperandId more = Emit(Boolean, builder.Binop(BinOp.Lt, ArithMode.Default, builder.Copy(builder.LocalPlace(position)), builder.Const(owner._builder.IntConstant(index, length))));
            builder.Branch(more, step, done, SourceSpan.None);
            builder.SetBlock(step);
            OperandId at = builder.Copy(builder.LocalPlace(position));
            Value(builder.Project(left, ProjectionKind.Index, at.Index), builder.Project(right, ProjectionKind.Index, at.Index), element);
            OperandId next = Emit(index, builder.Binop(BinOp.Add, ArithMode.Wrap, builder.Copy(builder.LocalPlace(position)), builder.Const(owner._builder.IntConstant(index, 1))));
            builder.Assign(builder.LocalPlace(position), builder.Use(next), SourceSpan.None);
            builder.Goto(test, SourceSpan.None);
            builder.SetBlock(done);
        }

        private void Payloads(PlaceId left, PlaceId right, TypeId payload, bool failable)
        {
            OperandId present = Emit(Boolean, builder.HasPayload(left));
            Same(present, Emit(Boolean, builder.HasPayload(right)));
            BlockId some = builder.NewBlock();
            BlockId none = builder.NewBlock();
            BlockId join = builder.NewBlock();
            builder.Branch(present, some, none, SourceSpan.None);
            builder.SetBlock(some);
            if (Module.Types[payload.Index].Kind != TypeKind.Void)
            {
                Value(builder.Project(left, ProjectionKind.Payload, 0), builder.Project(right, ProjectionKind.Payload, 0), payload);
            }

            builder.Goto(join, SourceSpan.None);
            builder.SetBlock(none);
            if (failable)
            {
                TypeId error = IrTyper.OfRvalue(Module, body, builder.Err(left));
                Same(Emit(error, builder.Err(left)), Emit(error, builder.Err(right)));
            }

            builder.Goto(join, SourceSpan.None);
            builder.SetBlock(join);
        }

        private void Members(PlaceId left, PlaceId right, UnionDecl declaration)
        {
            TypeId tag = owner._builder.Primitive(TypeKind.U32);
            OperandId member = Emit(tag, builder.Tag(left));
            Same(member, Emit(tag, builder.Tag(right)));
            BlockId join = builder.NewBlock();
            BlockId fallback = builder.NewBlock();
            List<BlockId> blocks = [.. Enumerable.Range(0, declaration.Members.Count).Select(_ => builder.NewBlock())];
            builder.Switch(member, [new SwitchCase(owner._builder.IntConstant(tag, UnionDecl.NoMemberTag), join), .. blocks.Select((block, k) => new SwitchCase(owner._builder.IntConstant(tag, UnionDecl.TagOf(k)), block))], fallback, SourceSpan.None);
            builder.SetBlock(fallback);
            builder.Unreachable(UnreachableMode.Default, SourceSpan.None);
            for (int k = 0; k < blocks.Count; k++)
            {
                builder.SetBlock(blocks[k]);
                Value(builder.Project(left, ProjectionKind.Payload, k), builder.Project(right, ProjectionKind.Payload, k), Module.UnionMembers[declaration.Members.Start + k]);
                builder.Goto(join, SourceSpan.None);
            }

            builder.SetBlock(join);
        }
    }
}
