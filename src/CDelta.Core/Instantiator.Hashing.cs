using CDelta.Diagnostics;
using CDelta.Ir;

namespace CDelta.Core;

public sealed partial class Instantiator
{
    private const string HashCodeMethod = "GetHashCode";
    private const ulong HashStart = 0xcbf29ce484222325;
    private const ulong BytePrime = 0x100000001b3;
    private const ulong FirstMixer = 0xff51afd7ed558ccd;
    private const ulong SecondMixer = 0xc4ceb9fe1a85ec53;
    private const int MixShift = 33;
    private const int HalfWidth = 32;
    private const int BitsPerByte = 8;
    private const string RuneKey = Module.CorelibPackage + Module.PackageSeparator + "System.Text.Rune";

    private readonly Dictionary<TypeId, FunctionId> _hashes = [];

    private FunctionId Hashing(TypeId type, SourceSpan span)
    {
        if (_hashes.TryGetValue(type, out FunctionId existing))
        {
            return existing;
        }

        string key = "synthetic:hash<" + IrPrinter.TypeText(_destination, type) + ">";
        List<ParamDecl> parameters = [new(_destination.Intern("a"), type, ParamMode.Value)];
        TypeId integer = _builder.Primitive(TypeKind.I32);
        FunctionId id = _builder.DeclareFunction(key, key, SourceSpan.None, Origin.Synthetic, parameters, false, integer, CallConv.Default, LinkageKind.Internal, null, []);
        _hashes.Add(type, id);

        var body = new Body();
        var builder = new FunctionBuilder(_destination, body);
        LocalId value = builder.NewLocal("a", type, LocalKind.Param, SourceSpan.None);
        builder.SetBlock(builder.NewBlock());
        var hasher = new Hasher(this, builder, span);
        OperandId wide = hasher.Of(builder.LocalPlace(value), type);
        OperandId folded = hasher.Xor(wide, hasher.ShiftRight(wide, HalfWidth));
        TypeId unsigned = _builder.Primitive(TypeKind.U32);
        OperandId narrow = hasher.Emit(unsigned, builder.Cast(CastKind.IntInt, ArithMode.Wrap, folded, unsigned));
        builder.Return(hasher.Emit(integer, builder.Cast(CastKind.IntInt, ArithMode.Wrap, narrow, integer)), SourceSpan.None);
        _destination.Bodies[id.Index] = body;
        return id;
    }

    private sealed class Hasher(Instantiator owner, FunctionBuilder builder, SourceSpan span)
    {
        private Module Module => owner._destination;

        private TypeId Long => owner._builder.Primitive(TypeKind.U64);

        public OperandId Of(PlaceId place, TypeId type)
        {
            TypeNode node = Module.Types[type.Index];
            switch (node.Kind)
            {
                case TypeKind.Struct when Module.Text(Module.Structs[node.A].Key) != RuneKey:
                    return Fields(place, type, node);
                case TypeKind.Array:
                    return Elements(place, new TypeId(node.A), node.B);
                case TypeKind.Slice when Module.Types[node.A].Kind is TypeKind.U8 or TypeKind.I8:
                    return Bytes(place, new TypeId(node.A));
                case TypeKind.Slice:
                    TypeId pointer = owner._builder.Pointer(new TypeId(node.A), node.Flags & TypeFlags.Const);
                    OperandId start = Emit(pointer, builder.Cast(CastKind.SlicePtr, ArithMode.Default, builder.Copy(place), pointer));
                    OperandId address = Emit(Long, builder.Cast(CastKind.PtrInt, ArithMode.Default, start, Long));
                    OperandId length = Emit(owner._builder.Primitive(TypeKind.I32), builder.Len(place));
                    return Combine(address, Widen(length));
                case TypeKind.Dyn:
                    return Combine(Widen(owner.Word(builder, place, 0)), Widen(owner.Word(builder, place, 1)));
                case TypeKind.Closure:
                    return Combine(Widen(owner.Word(builder, place, 1)), Widen(owner.Word(builder, place, 0)), Bits(owner.ContextWord(builder, place), owner._builder.Primitive(TypeKind.U64)));
                case TypeKind.Optional:
                    return Optional(place, new TypeId(node.A));
                case TypeKind.Union:
                    return Members(place, Module.Unions[node.A]);
                case TypeKind.I128 or TypeKind.U128:
                    PlaceId halves = owner.Reinterpret(builder, place, owner._builder.ArrayOf(Long, 2));
                    return Combine(Element(halves, 0), Element(halves, 1));
                case TypeKind.Result or TypeKind.Opaque:
                    throw new InvalidOperationException("no hash is defined for " + IrPrinter.TypeText(Module, type));
                case TypeKind.F16 or TypeKind.F32 or TypeKind.F64:
                    return Floating(place, type);
                default:
                    return Mix(Bits(place, type));
            }
        }

        public OperandId Emit(TypeId type, RvalueId rvalue)
        {
            LocalId local = builder.NewLocal(null, type, LocalKind.Temp, SourceSpan.None);
            builder.Assign(builder.LocalPlace(local), rvalue, SourceSpan.None);
            return builder.Copy(builder.LocalPlace(local));
        }

        public OperandId Xor(OperandId left, OperandId right) => Emit(Long, builder.Binop(BinOp.Xor, ArithMode.Default, left, right));

        public OperandId ShiftRight(OperandId value, int count) => Emit(Long, builder.Binop(BinOp.Shr, ArithMode.Default, value, Constant((ulong)count)));

        private OperandId Constant(ulong value) => builder.Const(owner._builder.IntConstant(Long, value));

        private OperandId Multiply(OperandId left, ulong right) => Emit(Long, builder.Binop(BinOp.Mul, ArithMode.Wrap, left, Constant(right)));

        private OperandId Widen(OperandId value) => Emit(Long, builder.Cast(CastKind.IntInt, ArithMode.Wrap, value, Long));

        private OperandId Mix(OperandId value)
        {
            value = Xor(value, ShiftRight(value, MixShift));
            value = Multiply(value, FirstMixer);
            value = Xor(value, ShiftRight(value, MixShift));
            value = Multiply(value, SecondMixer);
            return Xor(value, ShiftRight(value, MixShift));
        }

        private OperandId Step(OperandId hash, OperandId part) => Mix(Xor(hash, part));

        private OperandId Combine(params OperandId[] parts) => parts.Aggregate(Constant(HashStart), Step);

        private OperandId Element(PlaceId array, int index)
        {
            OperandId at = builder.Const(owner._builder.IntConstant(owner._builder.Primitive(TypeKind.I32), index));
            return builder.Copy(builder.Project(array, ProjectionKind.Index, at.Index));
        }

        private OperandId Bits(PlaceId place, TypeId type)
        {
            int size = new TypeLayouts(Module, owner._facts!.Target).Of(type).Size;
            TypeId unsigned = owner._builder.Primitive(size switch
            {
                sizeof(byte) => TypeKind.U8,
                sizeof(ushort) => TypeKind.U16,
                sizeof(uint) => TypeKind.U32,
                _ => TypeKind.U64,
            });
            return Widen(builder.Copy(owner.Reinterpret(builder, place, unsigned)));
        }

        private OperandId Floating(PlaceId place, TypeId type)
        {
            LocalId bits = builder.NewLocal(null, Long, LocalKind.Temp, SourceSpan.None);
            builder.Assign(builder.LocalPlace(bits), builder.Use(Bits(place, type)), SourceSpan.None);
            TypeId boolean = owner._builder.Primitive(TypeKind.Bool);
            LocalId magnitude = builder.NewLocal(null, Long, LocalKind.Temp, SourceSpan.None);
            int width = new TypeLayouts(Module, owner._facts!.Target).Of(type).Size * BitsPerByte;
            ulong negativeZero = 1UL << (width - 1);
            builder.Assign(builder.LocalPlace(magnitude), builder.Use(builder.Copy(builder.LocalPlace(bits))), SourceSpan.None);
            OperandId negative = Emit(boolean, builder.Binop(BinOp.Eq, ArithMode.Default, builder.Copy(builder.LocalPlace(bits)), Constant(negativeZero)));
            BlockId clear = builder.NewBlock();
            BlockId join = builder.NewBlock();
            builder.Branch(negative, clear, join, SourceSpan.None);
            builder.SetBlock(clear);
            builder.Assign(builder.LocalPlace(magnitude), builder.Use(Constant(0)), SourceSpan.None);
            builder.Goto(join, SourceSpan.None);
            builder.SetBlock(join);
            return Mix(builder.Copy(builder.LocalPlace(magnitude)));
        }

        private OperandId Fields(PlaceId place, TypeId type, TypeNode node)
        {
            if (owner.FindImpl(type, IrTypes.HashOverrideKey) is { } declared)
            {
                return CallOverride(declared, place);
            }

            if (owner.FindEquatable(type) is not null)
            {
                owner.Refuse(DiagnosticCode.CD5008, span);
                return Constant(HashStart);
            }

            owner.RefuseOverlap(new StructId(node.A), span);
            StructDecl declaration = Module.Structs[node.A];
            OperandId hash = Constant(HashStart);
            for (int i = 0; i < declaration.Fields.Count; i++)
            {
                hash = Step(hash, Of(builder.Project(place, ProjectionKind.Field, i), IrSubstitution.FieldType(Module, node, i)));
            }

            return hash;
        }

        private OperandId CallOverride((ImplDecl Impl, Dictionary<int, TypeId> Bindings) hashCode, PlaceId place)
        {
            FunctionId target = owner.ReachImplMethod(hashCode.Impl, hashCode.Bindings, HashCodeMethod);
            TypeId receiver = Module.Params[Module.Functions[target.Index].Params.Start].Type;
            bool mutable = !Module.Types[receiver.Index].Flags.HasFlag(TypeFlags.Const);
            OperandId address = Emit(receiver, builder.Addr(place, mutable));
            OperandId code = Emit(owner._builder.Primitive(TypeKind.I32), builder.CallDirect(target, [address]));
            TypeId unsigned = owner._builder.Primitive(TypeKind.U32);
            return Widen(Emit(unsigned, builder.Cast(CastKind.IntInt, ArithMode.Wrap, code, unsigned)));
        }

        private OperandId Elements(PlaceId place, TypeId element, int length)
        {
            OperandId hash = Constant(HashStart);
            for (int i = 0; i < length; i++)
            {
                OperandId at = builder.Const(owner._builder.IntConstant(owner._builder.Primitive(TypeKind.I32), i));
                hash = Step(hash, Of(builder.Project(place, ProjectionKind.Index, at.Index), element));
            }

            return hash;
        }

        private OperandId Bytes(PlaceId place, TypeId element)
        {
            TypeId index = owner._builder.Primitive(TypeKind.I32);
            TypeId boolean = owner._builder.Primitive(TypeKind.Bool);
            LocalId hash = builder.NewLocal(null, Long, LocalKind.Temp, SourceSpan.None);
            LocalId position = builder.NewLocal(null, index, LocalKind.Temp, SourceSpan.None);
            builder.Assign(builder.LocalPlace(hash), builder.Use(Constant(HashStart)), SourceSpan.None);
            builder.Assign(builder.LocalPlace(position), builder.Use(builder.Const(owner._builder.IntConstant(index, 0))), SourceSpan.None);
            OperandId length = Emit(index, builder.Len(place));
            BlockId test = builder.NewBlock();
            BlockId step = builder.NewBlock();
            BlockId done = builder.NewBlock();
            builder.Goto(test, SourceSpan.None);
            builder.SetBlock(test);
            OperandId more = Emit(boolean, builder.Binop(BinOp.Lt, ArithMode.Default, builder.Copy(builder.LocalPlace(position)), length));
            builder.Branch(more, step, done, SourceSpan.None);
            builder.SetBlock(step);
            OperandId at = builder.Copy(builder.LocalPlace(position));
            OperandId item = Emit(element, builder.Use(builder.Copy(builder.Project(place, ProjectionKind.Index, at.Index))));
            OperandId mixed = Multiply(Xor(builder.Copy(builder.LocalPlace(hash)), Widen(item)), BytePrime);
            builder.Assign(builder.LocalPlace(hash), builder.Use(mixed), SourceSpan.None);
            OperandId next = Emit(index, builder.Binop(BinOp.Add, ArithMode.Wrap, builder.Copy(builder.LocalPlace(position)), builder.Const(owner._builder.IntConstant(index, 1))));
            builder.Assign(builder.LocalPlace(position), builder.Use(next), SourceSpan.None);
            builder.Goto(test, SourceSpan.None);
            builder.SetBlock(done);
            return builder.Copy(builder.LocalPlace(hash));
        }

        private OperandId Optional(PlaceId place, TypeId payload)
        {
            TypeId boolean = owner._builder.Primitive(TypeKind.Bool);
            LocalId hash = builder.NewLocal(null, Long, LocalKind.Temp, SourceSpan.None);
            OperandId present = Emit(boolean, builder.HasPayload(place));
            BlockId some = builder.NewBlock();
            BlockId none = builder.NewBlock();
            BlockId join = builder.NewBlock();
            builder.Branch(present, some, none, SourceSpan.None);
            builder.SetBlock(some);
            OperandId inner = Of(builder.Project(place, ProjectionKind.Payload, 0), payload);
            builder.Assign(builder.LocalPlace(hash), builder.Use(Combine(Constant(1), inner)), SourceSpan.None);
            builder.Goto(join, SourceSpan.None);
            builder.SetBlock(none);
            builder.Assign(builder.LocalPlace(hash), builder.Use(Combine(Constant(0))), SourceSpan.None);
            builder.Goto(join, SourceSpan.None);
            builder.SetBlock(join);
            return builder.Copy(builder.LocalPlace(hash));
        }

        private OperandId Members(PlaceId place, UnionDecl declaration)
        {
            TypeId tag = owner._builder.Primitive(TypeKind.U32);
            LocalId hash = builder.NewLocal(null, Long, LocalKind.Temp, SourceSpan.None);
            OperandId member = Emit(tag, builder.Tag(place));
            BlockId join = builder.NewBlock();
            BlockId fallback = builder.NewBlock();
            List<BlockId> blocks = [.. Enumerable.Range(0, declaration.Members.Count).Select(_ => builder.NewBlock())];
            BlockId none = builder.NewBlock();
            builder.Switch(member, [new SwitchCase(owner._builder.IntConstant(tag, UnionDecl.NoMemberTag), none), .. blocks.Select((block, k) => new SwitchCase(owner._builder.IntConstant(tag, UnionDecl.TagOf(k)), block))], fallback, SourceSpan.None);
            builder.SetBlock(fallback);
            builder.Unreachable(UnreachableMode.Default, SourceSpan.None);
            builder.SetBlock(none);
            builder.Assign(builder.LocalPlace(hash), builder.Use(Combine(Constant(0))), SourceSpan.None);
            builder.Goto(join, SourceSpan.None);
            for (int k = 0; k < blocks.Count; k++)
            {
                builder.SetBlock(blocks[k]);
                OperandId inner = Of(builder.Project(place, ProjectionKind.Payload, k), Module.UnionMembers[declaration.Members.Start + k]);
                builder.Assign(builder.LocalPlace(hash), builder.Use(Combine(Constant((ulong)UnionDecl.TagOf(k)), inner)), SourceSpan.None);
                builder.Goto(join, SourceSpan.None);
            }

            builder.SetBlock(join);
            return builder.Copy(builder.LocalPlace(hash));
        }
    }
}
