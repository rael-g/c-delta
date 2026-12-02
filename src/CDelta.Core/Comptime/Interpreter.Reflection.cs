using CDelta.Diagnostics;
using CDelta.Ir;

namespace CDelta.Core.Comptime;

internal sealed partial class Interpreter
{
    private const int KindSize = 4;
    private const string NoSuchMember = "the type has no such member";

    private enum ReflectedKind
    {
        Bool,
        Int,
        Float,
        Pointer,
        Span,
        Struct,
        Enum,
        Union,
        Optional,
        Result,
        Delegate,
        FunctionPointer,
        Interface,
        Void,
    }

    private Value TypeInfoMember(string name, TypeId type, SourceSpan span)
    {
        TypeNode node = _module.Types[type.Index];
        switch (name)
        {
            case IrTyper.TypeInfoKindIntrinsic:
                return Scalars.Encode((int)KindOf(node.Kind, span), KindSize);
            case IrTyper.TypeInfoNameIntrinsic:
                return ByteSlice(System.Text.Encoding.UTF8.GetBytes(NameOf(node, span)));
            case IrTyper.TypeInfoSizeIntrinsic:
                return Scalars.Encode(SizeOf(type), SliceLengthSize);
            case IrTyper.TypeInfoAlignmentIntrinsic:
                return Scalars.Encode(AlignOf(type), SliceLengthSize);
            case IrTyper.TypeInfoSignedIntrinsic:
                TypeKind scalar = IrTypes.ScalarKind(_module, type);
                return Scalars.Encode(IrTypes.IsInteger(scalar) && IrTypes.IsSigned(scalar, _target) ? 1 : 0, 1);
            default:
                return node.Kind is TypeKind.Ptr or TypeKind.Slice or TypeKind.Optional or TypeKind.Array
                    ? _memory.TypeHandle(node.A)
                    : throw new ComptimeError(DiagnosticCode.CD4010, NoSuchMember, span);
        }
    }

    private static ReflectedKind KindOf(TypeKind kind, SourceSpan span) => kind switch
    {
        TypeKind.Bool => ReflectedKind.Bool,
        TypeKind.F16 or TypeKind.F32 or TypeKind.F64 => ReflectedKind.Float,
        TypeKind.Ptr => ReflectedKind.Pointer,
        TypeKind.Slice => ReflectedKind.Span,
        TypeKind.Struct => ReflectedKind.Struct,
        TypeKind.Enum => ReflectedKind.Enum,
        TypeKind.Union => ReflectedKind.Union,
        TypeKind.Optional => ReflectedKind.Optional,
        TypeKind.Result => ReflectedKind.Result,
        TypeKind.Closure => ReflectedKind.Delegate,
        TypeKind.Fn => ReflectedKind.FunctionPointer,
        TypeKind.Interface or TypeKind.Dyn => ReflectedKind.Interface,
        TypeKind.Void => ReflectedKind.Void,
        _ when IrTypes.IsInteger(kind) => ReflectedKind.Int,
        _ => throw new ComptimeError(DiagnosticCode.CD4010, NoSuchMember, span),
    };

    private string NameOf(TypeNode node, SourceSpan span)
    {
        switch (node.Kind)
        {
            case TypeKind.Struct:
                return SimpleName(_module.Text(_module.Structs[node.A].Name));
            case TypeKind.Enum:
                return SimpleName(_module.Text(_module.Enums[node.A].Name));
            case TypeKind.Bool:
                return nameof(Boolean);
            case TypeKind.I8:
                return nameof(SByte);
            case TypeKind.I16:
                return nameof(Int16);
            case TypeKind.I32:
                return nameof(Int32);
            case TypeKind.I64:
                return nameof(Int64);
            case TypeKind.I128:
                return nameof(Int128);
            case TypeKind.U8:
                return nameof(Byte);
            case TypeKind.U16:
                return nameof(UInt16);
            case TypeKind.U32:
                return nameof(UInt32);
            case TypeKind.U64:
                return nameof(UInt64);
            case TypeKind.U128:
                return nameof(UInt128);
            case TypeKind.ISize:
                return nameof(IntPtr);
            case TypeKind.USize:
                return nameof(UIntPtr);
            case TypeKind.F16:
                return nameof(Half);
            case TypeKind.F32:
                return nameof(Single);
            case TypeKind.F64:
                return nameof(Double);
            default:
                throw new ComptimeError(DiagnosticCode.CD4010, NoSuchMember, span);
        }
    }

    private static string SimpleName(string name)
    {
        int arguments = name.IndexOf('<', StringComparison.Ordinal);
        string definition = arguments < 0 ? name : name[..arguments];
        return definition[(definition.LastIndexOf('.') + 1)..];
    }
}
