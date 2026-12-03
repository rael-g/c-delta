using System.Globalization;
using System.Numerics;
using CDelta.Diagnostics;
using CDelta.Ir;

namespace CDelta.Core.Comptime;

internal sealed partial class Interpreter
{
    private const int ArchitecturePart = 0;
    private const int SystemPart = 1;
    private const int AbiPart = 2;
    private const int LittleEndian = 0;
    private const string UnknownTarget = "the target has no member of this enum";
    private const string UndefinedOption = "the build option is not defined";
    private const string MistypedOption = "the build option is declared with another type";
    private const string UnconvertibleOption = "the build option does not convert to the requested type";

    private enum SystemMember
    {
        Linux,
        Windows,
        MacOs,
        FreeBsd,
        Wasi,
        Freestanding,
    }

    private enum ArchitectureMember
    {
        X86_64,
        Aarch64,
        X86,
        Arm,
        RiscV32,
        RiscV64,
        Wasm32,
    }

    private enum AbiMember
    {
        Gnu,
        Musl,
        Msvc,
        None,
    }

    private Value Builtin(Body body, Allocation[] frame, RvalueId id, Rvalue rvalue, string name, SourceSpan span)
    {
        BuildFacts facts = _facts ?? throw new ComptimeError(DiagnosticCode.CD4010, NotAtComptime, span);
        if (name == IrTyper.BuiltinOptionIntrinsic)
        {
            return Option(body, frame, rvalue, facts, span);
        }

        if (name == IrTyper.BuiltinComptimeAllocatorIntrinsic)
        {
            return ComptimeAllocator();
        }

        TypeId type = IrTyper.OfRvalue(_module, body, id);
        string[] triple = facts.Target.Triple.Split('-');
        int value = name switch
        {
            IrTyper.BuiltinOsIntrinsic => (int)SystemOf(triple[SystemPart]),
            IrTyper.BuiltinArchIntrinsic => (int)ArchitectureOf(triple[ArchitecturePart], span),
            IrTyper.BuiltinAbiIntrinsic => (int)AbiOf(triple[AbiPart]),
            IrTyper.BuiltinModeIntrinsic => (int)facts.Mode,
            IrTyper.BuiltinEndianIntrinsic => LittleEndian,
            IrTyper.BuiltinPointerSizeIntrinsic => facts.Target.PointerSize,
            IrTyper.BuiltinLinkLibCIntrinsic => facts.LinkLibC && SystemOf(triple[SystemPart]) != SystemMember.Freestanding ? 1 : 0,
            IrTyper.BuiltinIsTestIntrinsic => facts.IsTest ? 1 : 0,
            IrTyper.BuiltinSafetyChecksIntrinsic => ChecksOn(facts) ? 1 : 0,
            _ => throw new ComptimeError(DiagnosticCode.CD4010, NotAtComptime, span),
        };
        return Scalars.Encode(value, SizeOf(type));
    }

    private bool ChecksOn(BuildFacts facts) => _safety switch
    {
        SafetyOverride.On => true,
        SafetyOverride.Off => false,
        _ => facts.Mode is BuildMode.Debug or BuildMode.ReleaseSafe,
    };

    private static SystemMember SystemOf(string system) => system switch
    {
        "linux" => SystemMember.Linux,
        "windows" => SystemMember.Windows,
        "macos" => SystemMember.MacOs,
        "freebsd" => SystemMember.FreeBsd,
        "wasi" => SystemMember.Wasi,
        _ => SystemMember.Freestanding,
    };

    private static ArchitectureMember ArchitectureOf(string architecture, SourceSpan span) => architecture switch
    {
        "x86_64" => ArchitectureMember.X86_64,
        "aarch64" => ArchitectureMember.Aarch64,
        "x86" => ArchitectureMember.X86,
        "wasm32" => ArchitectureMember.Wasm32,
        _ when architecture.StartsWith("thumb", StringComparison.Ordinal) => ArchitectureMember.Arm,
        _ when architecture.StartsWith("riscv32", StringComparison.Ordinal) => ArchitectureMember.RiscV32,
        _ when architecture.StartsWith("riscv64", StringComparison.Ordinal) => ArchitectureMember.RiscV64,
        _ => throw new ComptimeError(DiagnosticCode.CD4010, UnknownTarget, span),
    };

    private static AbiMember AbiOf(string abi) => abi switch
    {
        "gnu" => AbiMember.Gnu,
        "musl" => AbiMember.Musl,
        "msvc" => AbiMember.Msvc,
        _ => AbiMember.None,
    };

    private Value Option(Body body, Allocation[] frame, Rvalue rvalue, BuildFacts facts, SourceSpan span)
    {
        var type = new TypeId(_memory.ResolveType(Operand(body, frame, body.Args[rvalue.Args.Start], span), span));
        string name = System.Text.Encoding.UTF8.GetString(SliceBytes(Operand(body, frame, body.Args[rvalue.Args.Start + 1], span), span));
        if (!facts.Options.TryGetValue(name, out BuildOption option))
        {
            throw new ComptimeError(DiagnosticCode.CD4014, UndefinedOption, span);
        }

        if (option.Type is { } declared && !BuildOptionTypes.Matches(_module, type, declared))
        {
            throw new ComptimeError(DiagnosticCode.CD4014, MistypedOption, span);
        }

        return Converted(option.Value, type) ?? throw new ComptimeError(DiagnosticCode.CD4014, UnconvertibleOption, span);
    }

    private Value? Converted(string text, TypeId type)
    {
        TypeNode node = _module.Types[type.Index];
        switch (node.Kind)
        {
            case TypeKind.Bool:
                return bool.TryParse(text, out bool flag) ? Scalars.Encode(flag ? 1 : 0, 1) : null;
            case TypeKind.F16 or TypeKind.F32 or TypeKind.F64:
                return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double number) ? WriteFloat(number, type) : null;
            case TypeKind.Slice when _module.Types[node.A].Kind == TypeKind.U8:
                return ByteSlice(System.Text.Encoding.UTF8.GetBytes(text));
            case TypeKind.Enum:
                EnumDecl declaration = _module.Enums[node.A];
                for (int i = 0; i < declaration.Members.Count; i++)
                {
                    EnumMember member = _module.EnumMembers[declaration.Members.Start + i];
                    if (_module.Text(member.Name) == text)
                    {
                        return Scalars.Encode((BigInteger)member.Value, SizeOf(type));
                    }
                }

                return null;
            default:
                return IrTypes.IsInteger(node.Kind)
                    && BigInteger.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out BigInteger integer)
                    && Scalars.Fits(integer, IrTypes.BitWidth(node.Kind, _target), IrTypes.IsSigned(node.Kind, _target))
                        ? Scalars.Encode(integer, SizeOf(type))
                        : null;
        }
    }
}
