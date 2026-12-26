using System.Text;
using CDelta.Ir;

namespace CDelta.Backend.C;

public static class CBackend
{
    public static CBackendOutput Generate(Module source, BackendOptions options)
    {
        Module module = AsWritten(source);
        var names = new CNames(module, options.PackageName, options.Implemented);
        var state = new CEmitState();
        List<FunctionId> order = IrPrinter.OrderedFunctions(module);

        var prototypes = new StringBuilder();
        var definitions = new StringBuilder();
        foreach (FunctionId function in order)
        {
            if (module.Functions[function.Index].Origin.Kind != OriginKind.CHeader && module.Text(module.Functions[function.Index].Key) != IrTypes.LibcWriteStdoutKey)
            {
                prototypes.Append(CFunctionWriter.Signature(module, function, names, false, null, null, options.SharedLibrary)).Append(";\n");
            }

            if (module.Bodies[function.Index] is not null)
            {
                definitions.Append('\n').Append(new CFunctionWriter(module, function, names, options, state).Write());
            }
        }

        FunctionId? handler = PanicHandler(module);
        bool faults = options.StackTraces && options.FrameCapture && options.LinkLibC && state.HasEntry;
        if (faults)
        {
            state.UsesPanic = true;
        }

        IEnumerable<CImportDecl> implemented = options.Implemented?.Values.Select(declaration => declaration.Import) ?? [];
        var text = new StringBuilder(ImportLines(module.CImports.Concat(implemented), options.HeaderSpellings));
        text.Append(CPrelude.Includes);
        if (UsesInt128(module))
        {
            text.Append('\n').Append(module.Target is { NativeInt128: false } ? CPrelude.EmulatedInt128 + "\n" + CInt128.Helpers : CPrelude.NativeInt128);
        }

        if (UsesF16(module))
        {
            string halves = module.Target is { NativeF16: false }
                ? CPrelude.EmulatedF16
                : CPrelude.NativeF16;
            text.Append('\n').Append(halves).Append('\n').Append(CPrelude.F16Helpers);
        }

        if (options.SharedLibrary)
        {
            text.Append('\n').Append(CPrelude.ExportMarker);
        }
        if (UsesLinkageMarkers(module))
        {
            text.Append('\n').Append(CPrelude.LinkageMarkers);
        }

        if (state.UsesUnusedMarker)
        {
            text.Append('\n').Append(CPrelude.UnusedMarker);
        }

        if (state.UsesAlloca)
        {
            text.Append('\n').Append(CPrelude.Alloca);
        }

        if (state.UsesReport && options.LinkLibC)
        {
            state.UsesTrace = true;
        }

        if (state.UsesTrace)
        {
            bool printed = options.LinkLibC && (state.UsesPanic && handler is null || state.UsesReport || state.UsesTracePrint);
            text.Append('\n').Append(ThreadLocalFor(CPrelude.TraceCounter, options));
            if (state.UsesTracePush || printed)
            {
                text.Append(ThreadLocalFor(CPrelude.TraceRing, options));
            }

            if (state.UsesTracePush)
            {
                text.Append(CPrelude.TracePush);
            }
        }

        bool entry = state.HasEntry && options.LinkLibC;
        if (entry)
        {
            text.Append('\n').Append(Packaged(CPrelude.EntryProtocol, options));
        }

        if (faults)
        {
            text.Append(Packaged(CPrelude.FaultProtocol, options));
        }

        bool writesStdout = module.FunctionsByKey.ContainsKey(IrTypes.LibcWriteStdoutKey) && options.LinkLibC;
        if (writesStdout)
        {
            text.Append('\n').Append(Packaged(CPrelude.StdoutProtocol, options));
        }

        bool defaultPanic = state.UsesPanic && handler is null;
        bool report = state.UsesReport && options.LinkLibC;
        bool tracePrinted = state.UsesTracePrint && options.LinkLibC;
        if (options.LinkLibC && (defaultPanic || report || tracePrinted))
        {
            text.Append('\n').Append(Packaged(CPrelude.LibcProtocol, options)).Append('\n').Append(Packaged(CPrelude.LibcWriters, options));
            if (state.UsesTrace)
            {
                text.Append(Packaged(CPrelude.TracePrint, options));
            }
        }

        if (report)
        {
            text.Append('\n').Append(Packaged(CPrelude.ReportError, options));
        }

        bool captured = options.StackTraces && options.FrameCapture;
        bool stacks = captured && options.LinkLibC && defaultPanic;
        bool handled = captured && state.UsesPanic && handler is { } taking && TakesFrames(module, taking);
        if (stacks || handled || captured && state.UsesStackCapture)
        {
            text.Append('\n').Append(options.LinkLibC ? string.Empty : CPrelude.AbsoluteFrames).Append(CPrelude.StackTraces);
        }

        if (captured && state.UsesStackCapture)
        {
            text.Append(CPrelude.StackHere);
        }

        if (stacks)
        {
            text.Append(Packaged(CPrelude.StackPrint, options));
        }

        if (defaultPanic)
        {
            if (options.LinkLibC)
            {
                string printed = (state.UsesTrace ? "    cd_trace_print();\n" : string.Empty) + (stacks ? "    cd_stack_print();\n" : string.Empty);
                string withLibc = Packaged(CPrelude.PanicWithLibc, options)
                    .Replace("    @@TRACE_CALL@@\n", printed);
                text.Append('\n').Append(withLibc);
            }
            else
            {
                text.Append('\n').Append(CPrelude.PanicWithoutLibc);
            }

            text.Append('\n').Append(stacks ? CPrelude.PanicRecordingSite : CPrelude.PanicDirect);
        }
        else if (state.UsesPanic)
        {
            text.Append('\n').Append(CPrelude.PanicPrototype);
        }

        if (state.FloatCasts.Count > 0)
        {
            text.Append('\n').Append(FloatCastHelpers(module, state));
        }

        if (state.UsesBuildId)
        {
            text.Append('\n').Append(BuildIdConstant(module, captured));
        }

        var structs = new CStructWriter(module, names);
        List<StructId> structOrder = structs.DependencyOrder();
        if (structOrder.Count > 0)
        {
            text.Append('\n').Append(structs.ForwardDeclarations(structOrder));
        }

        var opaques = new StringBuilder();
        foreach (OpaqueId id in IrPrinter.OrderedOpaques(module))
        {
            if (!CNames.IsImported(module, module.Opaques[id.Index].Origin))
            {
                opaques.Append(CTypes.ForwardDeclaration(names.Opaque(id)));
            }
        }

        if (opaques.Length > 0)
        {
            text.Append('\n').Append(opaques);
        }

        var enums = new StringBuilder();
        foreach (EnumId id in IrPrinter.OrderedEnums(module))
        {
            EnumDecl declaration = module.Enums[id.Index];
            if (CNames.IsImported(module, declaration.Origin))
            {
                continue;
            }

            enums.Append("typedef ").Append(CTypes.Spell(module, names, declaration.Underlying)).Append(' ').Append(names.Enum(id)).Append(";\n");
        }

        if (enums.Length > 0)
        {
            text.Append('\n').Append(enums);
        }

        if (state.ErrorFromEnums.Count + state.ErrorToEnums.Count > 0)
        {
            text.Append('\n').Append(ErrorHelpers(module, names, state));
        }

        bool usesDyn = module.Types.Any(node => node.Kind == TypeKind.Dyn);
        bool usesClosure = module.Types.Any(node => node.Kind == TypeKind.Closure);
        if (usesDyn || usesClosure)
        {
            text.Append('\n').Append(CPrelude.FnType);
        }

        if (usesDyn)
        {
            text.Append(CPrelude.DynType);
        }

        if (usesClosure)
        {
            text.Append(CPrelude.ClosureType);
        }

        var unions = new StringBuilder();
        var declaredUnions = new HashSet<int>();
        foreach (TypeNode node in module.Types)
        {
            if (node.Kind == TypeKind.Union && declaredUnions.Add(node.A))
            {
                unions.Append(CTypes.UnionForwardDeclaration(names, node));
            }
        }

        if (unions.Length > 0)
        {
            text.Append('\n').Append(unions);
        }

        var emitted = new HashSet<string>();
        var slices = new StringBuilder();
        var declaredElements = new HashSet<string>();
        for (int i = 0; i < module.Types.Count; i++)
        {
            TypeNode node = module.Types[i];
            if (node.Kind == TypeKind.Slice && !IrTypes.ContainsComptimeOnly(module, new TypeId(i)) && emitted.Add(CTypes.SliceName(module, names, node)))
            {
                if (CTypes.IsNamedAggregate(module, new TypeId(node.A)))
                {
                    string element = CTypes.Spell(module, names, new TypeId(node.A));
                    if (declaredElements.Add(element))
                    {
                        slices.Append(CTypes.ForwardDeclaration(element));
                    }
                }

                slices.Append(CTypes.SliceDefinition(module, names, node));
            }
        }

        if (slices.Length > 0)
        {
            text.Append('\n').Append(slices);
        }

        var signatureElements = new StringBuilder();
        var functionPointers = new StringBuilder();
        for (int i = 0; i < module.Types.Count; i++)
        {
            if (module.Types[i].Kind == TypeKind.Fn && !IrTypes.ContainsComptimeOnly(module, new TypeId(i)))
            {
                CTypes.DeclareSignatureAggregates(module, names, new TypeId(i), declaredElements, signatureElements);
            }

            if (module.Types[i].Kind == TypeKind.Fn)
            {
                functionPointers.Append(CTypes.FunctionPointerDefinition(module, names, new TypeId(i)));
            }
        }

        if (signatureElements.Length > 0)
        {
            text.Append('\n').Append(signatureElements);
        }

        if (functionPointers.Length > 0)
        {
            text.Append('\n').Append(functionPointers);
        }

        if (state.UsesTextEql)
        {
            text.Append('\n').Append(CPrelude.TextEql);
        }

        if (state.UsesAtomics)
        {
            text.Append('\n').Append(CPrelude.Atomics);
        }

        if (state.UsesUtf8Next)
        {
            text.Append('\n').Append(CPrelude.Utf8Next);
        }

        List<(int ArrayType, int Struct)> typeOrder = structs.TypeOrder(structOrder);
        if (typeOrder.Count > 0)
        {
            text.Append('\n').Append(structs.Definitions(typeOrder, declared: declaredElements)).Append(structs.Assertions(structOrder));
        }

        var globals = new StringBuilder();
        foreach (GlobalId id in ReferencedFirst(module))
        {
            globals.Append(GlobalText(module, names, state, id, options.SharedLibrary));
        }

        if (module.Functions.Any(function => function.Origin.Kind == OriginKind.CLibrary))
        {
            text.Append('\n').Append(CPrelude.DeclaredBuiltins);
        }

        text.Append('\n').Append(prototypes);
        if (state.Adapters.Count > 0)
        {
            text.Append('\n').Append(string.Join("\n", state.Adapters.Values));
        }

        if (module.Impls.Count > 0)
        {
            text.Append('\n').Append(DispatchTables(module, names, state));
        }

        if (state.UsesPanic && handler is { } panicHandler)
        {
            text.Append('\n').Append(PanicDispatch(module, names, panicHandler, handled));
        }

        if (globals.Length > 0)
        {
            text.Append('\n').Append(globals);
        }

        if (faults)
        {
            bool framed = stacks || handled || captured && state.UsesStackCapture;
            text.Append('\n').Append(FaultPanic(module, names, framed));
        }

        text.Append(definitions.ToString()
            .Replace("    " + CFunctionWriter.EntryMarker + "\n", entry ? "    " + Packaged(CPrelude.EntryCall, options) + "\n" + (faults ? "    " + Packaged(CPrelude.FaultCall, options) + "\n" : string.Empty) : string.Empty)
            .Replace(CFunctionWriter.TraceSaveMarker, state.UsesTrace ? "uint32_t cd_trace_saved = cd_trace_len;" : string.Empty)
            .Replace(CFunctionWriter.TraceRestoreMarker, state.UsesTrace ? "cd_trace_len = cd_trace_saved;" : string.Empty));
        foreach (FunctionId id in order.Where(names.Implements))
        {
            text.Append('\n').Append(Implementation(module, names, id, options));
        }

        string? libc = (defaultPanic || report || tracePrinted || entry || writesStdout) && options.LinkLibC
            ? Packaged(CPrelude.LibcUnit + (entry ? CPrelude.EntryUnit : string.Empty) + (faults ? CPrelude.FaultUnit : string.Empty) + (writesStdout ? CPrelude.StdoutUnit : string.Empty), options)
            : null;
        string? functions = options.StackTraces ? FunctionTable(module, names, order, state) : null;
        return new CBackendOutput(text.ToString(), libc, CHeaderWriter.Write(module, names, options.PackageName, options.DependencyMajors, [.. implemented]), functions, options.DebugSymbols ? new DebugFormatterWriter(module, names).Write() : null);
    }

    private static Module AsWritten(Module module)
    {
        IrParseResult parsed = IrParser.Parse(IrPrinter.Print(module), _ => module.Target);
        return parsed.Module
            ?? throw new InvalidOperationException("the IR does not read back, line " + parsed.Line + ": " + parsed.Error);
    }

    private static string FunctionTable(Module module, CNames names, List<FunctionId> order, CEmitState state)
    {
        var table = new StringBuilder();
        foreach (FunctionId id in order)
        {
            if (module.Bodies[id.Index] is null || module.Functions[id.Index] is { Linkage: LinkageKind.Export, Origin.Kind: OriginKind.Synthetic })
            {
                continue;
            }

            FunctionDecl function = module.Functions[id.Index];
            string visibility = IrTypes.IsHiddenFromStackTraces(module, function) ? "hidden" : "-";
            table.Append(names.Function(id)).Append('\t').Append(visibility).Append('\t').Append(module.Text(function.Name)).Append('\n');
        }

        foreach (string thunk in state.DispatchThunks.Concat(state.Adapters.Keys))
        {
            table.Append(thunk).Append("\thidden\t").Append(thunk).Append('\n');
        }

        return table.ToString();
    }

    private static string Packaged(string template, BackendOptions options) =>
        template.Replace(CPrelude.PackageMarker, CNames.EscapePackage(options.PackageName));

    private static List<GlobalId> ReferencedFirst(Module module)
    {
        var ordered = new List<GlobalId>();
        var seen = new HashSet<int>();

        void Add(GlobalId id)
        {
            if (!seen.Add(id.Index))
            {
                return;
            }

            ConstId initializer = module.Globals[id.Index].Initializer;
            if (!initializer.IsNone)
            {
                foreach (int global in IrTypes.AddressedGlobals(module, initializer))
                {
                    Add(new GlobalId(global));
                }
            }

            ordered.Add(id);
        }

        foreach (GlobalId id in IrPrinter.OrderedGlobals(module))
        {
            Add(id);
        }

        return ordered;
    }

    private static string ThreadLocalFor(string text, BackendOptions options) =>
        options.LinkLibC ? text : text.Replace("_Thread_local ", string.Empty, StringComparison.Ordinal);

    private const int MinimumTableSlots = 1;
    private const string EmptySlot = "{ .fn = 0 }";

    public static string TableName(int impl) => "cd_vtable_" + impl;

    public static int ImplOf(Module module, TypeId type, TypeId contract)
    {
        for (int index = 0; index < module.Impls.Count; index++)
        {
            if (module.Impls[index].Type == type && module.Impls[index].Interface == contract)
            {
                return index;
            }
        }

        throw new InvalidOperationException("no implementation of an extended interface was kept");
    }

    private static string DispatchTables(Module module, CNames names, CEmitState state)
    {
        var text = new StringBuilder();
        for (int index = 0; index < module.Impls.Count; index++)
        {
            ImplDecl declared = module.Impls[index];
            int size = IrTypes.FlatMethods(module, declared.Interface).Count + IrTypes.ExtendedInterfaces(module, declared.Interface).Count;
            text.Append("static const cd_slot ").Append(TableName(index)).Append('[').Append(Math.Max(size, MinimumTableSlots)).Append("];\n");
        }

        for (int index = 0; index < module.Impls.Count; index++)
        {
            ImplDecl impl = module.Impls[index];
            var entries = new List<string>();
            List<(TypeId Owner, InterfaceMethod Method)> flat = IrTypes.FlatMethods(module, impl.Interface);
            for (int slot = 0; slot < flat.Count; slot++)
            {
                InterfaceMethod method = flat[slot].Method;
                string entry = EmptySlot;
                List<TypeId> expected = IrTypes.InterfaceMethodSignature(module, impl.Interface, slot)!.Value.Parameters;
                for (int i = 0; i < impl.Methods.Count && !method.IsStatic; i++)
                {
                    ImplMethod candidate = module.ImplMethods[impl.Methods.Start + i];
                    if (candidate.Name == method.Name && TakesParameters(module, candidate.Function, expected))
                    {
                        string thunk = "cd_dyn_" + index + "_" + slot;
                        state.DispatchThunks.Add(thunk);
                        text.Append(DispatchThunk(module, names, thunk, impl, slot, candidate.Function));
                        entry = "{ .fn = (cd_fn)" + thunk + " }";
                    }
                }

                entries.Add(entry);
            }

            foreach (TypeId extended in IrTypes.ExtendedInterfaces(module, impl.Interface))
            {
                entries.Add("{ .up = " + TableName(ImplOf(module, impl.Type, extended)) + " }");
            }

            if (entries.Count < MinimumTableSlots)
            {
                entries.Add(EmptySlot);
            }

            text.Append("static const cd_slot ").Append(TableName(index)).Append("[] = { ").Append(string.Join(", ", entries)).Append(" };\n");
        }

        return text.ToString();
    }

    private static bool TakesParameters(Module module, FunctionId function, List<TypeId> expected)
    {
        IdRange parameters = module.Functions[function.Index].Params;
        if (parameters.Count != expected.Count + 1)
        {
            return false;
        }

        for (int i = 0; i < expected.Count; i++)
        {
            if (module.Params[parameters.Start + 1 + i].Type != expected[i])
            {
                return false;
            }
        }

        return true;
    }

    private static string DispatchThunk(Module module, CNames names, string thunk, ImplDecl impl, int slot, FunctionId target)
    {
        (List<TypeId> parameters, TypeId result, _) = IrTypes.InterfaceMethodSignature(module, impl.Interface, slot)!.Value;
        string returned = CTypes.Spell(module, names, result);
        string self = CTypes.Spell(module, names, module.Params[module.Functions[target.Index].Params.Start].Type);
        var declared = new StringBuilder("void* self");
        StringBuilder passed = new StringBuilder("(").Append(self).Append(")self");
        for (int i = 0; i < parameters.Count; i++)
        {
            declared.Append(", ").Append(CTypes.Spell(module, names, parameters[i])).Append(" a").Append(i);
            passed.Append(", a").Append(i);
        }

        string call = names.Function(target) + "(" + passed + ");";
        return "static " + returned + " " + thunk + "(" + declared + ")\n{\n    " + (returned == "void" ? call : "return " + call) + "\n}\n";
    }

    private static string ErrorHelpers(Module module, CNames names, CEmitState state)
    {
        var text = new StringBuilder();
        foreach (int index in state.ErrorFromEnums.Union(state.ErrorToEnums))
        {
            EnumDecl declaration = module.Enums[index];
            string type = names.Enum(new EnumId(index));
            string suffix = CNames.MangleSpelling(type);
            var forward = new StringBuilder();
            var reverse = new StringBuilder();
            for (int i = 0; i < declaration.Members.Count; i++)
            {
                EnumMember member = module.EnumMembers[declaration.Members.Start + i];
                int code = module.ErrorNames[module.Text(member.Name)];
                string literal = CConstants.EnumLiteral(module, declaration, member.Value, type);
                forward.Append("    case ").Append(literal).Append(": return ").Append(code).Append(";\n");
                reverse.Append("    case ").Append(code).Append(": return ").Append(literal).Append(";\n");
            }

            if (state.ErrorFromEnums.Contains(index))
            {
                text.Append("static uint16_t cd_err_from_").Append(suffix).Append('(').Append(type).Append(" value)\n{\n    switch (value)\n    {\n");
                text.Append(forward).Append("    default: return 0;\n    }\n}\n\n");
            }

            if (state.ErrorToEnums.Contains(index))
            {
                text.Append("static ").Append(type).Append(" cd_err_to_").Append(suffix).Append("(uint16_t code)\n{\n    switch (code)\n    {\n");
                text.Append(reverse).Append("    default: return (").Append(type).Append(")0;\n    }\n}\n\n");
            }
        }

        return text.ToString();
    }

    private static string FloatCastHelpers(Module module, CEmitState state)
    {
        Target target = module.Target!.Value;
        var text = new StringBuilder();
        foreach ((string from, string to, bool trap) in state.FloatCasts)
        {
            TypeKind toKind = IrTypesByName(to);
            int bits = IrTypes.BitWidth(toKind, target);
            bool signed = IrTypes.IsSigned(toKind, target);
            string sourceC = CTypes.Primitive(IrTypesByName(from));
            string targetC = CTypes.Primitive(toKind);
            string high = (System.Numerics.BigInteger.One << (signed ? bits - 1 : bits)).ToString() + ".0";
            bool wide = toKind is TypeKind.I128 or TypeKind.U128;
            bool emulated = wide && !target.NativeInt128;
            string zero = emulated ? targetC + "_from_u64(0)" : "0";
            string least = !signed ? zero : wide ? WideLimit(targetC, emulated, true, true) : MinLiteral(bits);
            string greatest = wide ? WideLimit(targetC, emulated, signed, false) : MaxLiteral(bits, signed, targetC);
            string converted = emulated ? targetC + "_from_double((double)v)" : "(" + targetC + ")v";
            string low = signed ? "-" + high : "0.0";
            if (trap)
            {
                string lowerBound = signed && bits < 64 ? "v > (" + low + " - 1.0)" : signed ? "v >= " + low : "v > -1.0";
                text.Append("static inline ").Append(targetC).Append(" cd_f2i_trap_").Append(from).Append('_').Append(to).Append('(').Append(sourceC)
                    .Append(" v, const char* file, int32_t line)\n{\n    if (!(").Append(lowerBound).Append(" && v < ").Append(high)
                    .Append("))\n    {\n        cd_panic((const uint8_t*)\"float cast out of range\", 23, file, line);\n    }\n    return ").Append(converted).Append(";\n}\n\n");
            }
            else
            {
                text.Append("static inline ").Append(targetC).Append(" cd_f2i_wrap_").Append(from).Append('_').Append(to).Append('(').Append(sourceC)
                    .Append(" v)\n{\n    if (v != v)\n    {\n        return ").Append(zero).Append(";\n    }\n    if (v <= ").Append(low).Append(")\n    {\n        return ")
                    .Append(least).Append(";\n    }\n    if (v >= ").Append(high).Append(")\n    {\n        return ")
                    .Append(greatest).Append(";\n    }\n    return ").Append(converted).Append(";\n}\n\n");
            }

        }

        return text.ToString();
    }

    private static string WideLimit(string type, bool emulated, bool signed, bool lowest)
    {
        string low = lowest ? "0" : "UINT64_MAX";
        string high = !signed ? "UINT64_MAX" : lowest ? "((uint64_t)1 << 63)" : "(uint64_t)INT64_MAX";
        string bits = emulated
            ? "cd_u128_make(" + low + ", " + high + ")"
            : "(((cd_u128)" + high + " << 64) | (cd_u128)" + low + ")";
        return !signed ? bits : emulated ? type + "_of(" + bits + ")" : "(" + type + ")" + bits;
    }

    private static string MinLiteral(int bits) => bits == 64 ? "(-9223372036854775807LL - 1)" : "(" + (-(System.Numerics.BigInteger.One << (bits - 1))) + ")";

    private static string MaxLiteral(int bits, bool signed, string targetC)
    {
        System.Numerics.BigInteger max = (System.Numerics.BigInteger.One << (signed ? bits - 1 : bits)) - 1;
        return "((" + targetC + ")" + max + (bits == 64 ? (signed ? "LL" : "ULL") : "u") + ")";
    }

    private static TypeKind IrTypesByName(string name) =>
        Enum.GetValues<TypeKind>().First(kind => kind <= TypeKind.CULongLong && IrTypes.Name(kind) == name);

    internal static string ImportLines(IEnumerable<CImportDecl> imports, IReadOnlyDictionary<string, string>? spellings = null)
    {
        CImportDecl[] distinct = [.. imports.DistinctBy(import => string.Join('\n', import.Headers) + "\0" + string.Join('\n', import.Defines))];
        var text = new StringBuilder();
        foreach (CImportDecl import in distinct)
        {
            foreach (string define in import.Defines)
            {
                int equals = define.IndexOf('=');
                text.Append("#define ").Append(equals < 0 ? define + " 1" : define[..equals] + " " + define[(equals + 1)..]).Append('\n');
            }
        }

        foreach (CImportDecl import in distinct)
        {
            foreach (string header in import.Headers)
            {
                text.Append("#include ").Append(spellings?.GetValueOrDefault(header) ?? "\"" + header + "\"").Append('\n');
            }
        }

        return text.ToString();
    }

    /// <summary>What an export needs to implement a function of the module of an import.</summary>
    public static ImplementedDeclaration Declaration(Module declaring, FunctionId id)
    {
        (string prototype, string result) = CHeaderWriter.Declared(declaring, new CNames(declaring, string.Empty), id);
        return new ImplementedDeclaration(prototype, result, declaring.CImports[declaring.Functions[id.Index].Origin.ImportId]);
    }

    private static string Implementation(Module module, CNames names, FunctionId id, BackendOptions options)
    {
        FunctionDecl function = module.Functions[id.Index];
        string name = module.Text(function.ExportName);
        ImplementedDeclaration declared = options.Implemented![name];
        var text = new StringBuilder();
        if (options.SharedLibrary)
        {
            text.Append("CD_EXPORT ");
        }

        if (function.ExportWeak)
        {
            text.Append("CD_WEAK ");
        }

        if (!function.Section.IsNone)
        {
            text.Append("CD_SECTION_FN(").Append(CConstants.Quote(module.Text(function.Section))).Append(") ");
        }

        text.Append(declared.Prototype.Replace(CHeaderWriter.NameMarker, function.ExportWeak ? "CD_WEAK_NAME(" + name + ")" : name, StringComparison.Ordinal))
            .Append("\n{\n    ");
        List<string> arguments = [];
        for (int i = 0; i < function.Params.Count; i++)
        {
            TypeId type = module.Params[function.Params.Start + i].Type;
            string argument = CHeaderWriter.Argument(i);
            arguments.Add(IsAggregate(module, type) ? argument : "(" + CTypes.Spell(module, names, type) + ")" + argument);
        }

        if (module.Types[function.Return.Index].Kind != TypeKind.Void)
        {
            text.Append("return ").Append(IsAggregate(module, function.Return) ? string.Empty : "(" + declared.ReturnCast + ")");
        }

        text.Append(names.Function(id)).Append('(').Append(string.Join(", ", arguments)).Append(");\n}\n");
        if (function.ExportWeak)
        {
            text.Append("CD_WEAK_ALIAS(").Append(name).Append(")\n");
        }

        return text.ToString();
    }

    private static bool IsAggregate(Module module, TypeId type) =>
        module.Types[type.Index].Kind is TypeKind.Struct or TypeKind.Union or TypeKind.Array;

    public const string BuildIdPlaceholder = "@@CD_BUILD_ID@@";

    public const string BuildIdHighPlaceholder = "@@CD_BUILD_HIGH@@";

    public const string BuildIdLowPlaceholder = "@@CD_BUILD_LOW@@";

    private const string PanicHandlerAttribute = "cdelta.PanicHandler";

    private const int MessageAndPosition = 3;

    private static FunctionId? PanicHandler(Module module)
    {
        for (int i = 0; i < module.Functions.Count; i++)
        {
            FunctionDecl function = module.Functions[i];
            for (int a = 0; a < function.Attributes.Count; a++)
            {
                if (module.Text(module.Attributes[function.Attributes.Start + a].Name) == PanicHandlerAttribute)
                {
                    return new FunctionId(i);
                }
            }
        }

        return null;
    }

    private const string AccessFaultProbeKeySuffix = "Std.AccessFaults._probe";

    private static string FaultPanic(Module module, CNames names, bool framed)
    {
        string text = CPrelude.FaultPanic.Replace("    " + CPrelude.FaultFramesMarker + "\n", framed ? CPrelude.FaultFramesSet + "\n" : string.Empty);
        string probed = string.Empty;
        for (int i = 0; i < module.Globals.Count; i++)
        {
            if (module.Text(module.Globals[i].Key).EndsWith(AccessFaultProbeKeySuffix, StringComparison.Ordinal))
            {
                probed = CPrelude.FaultProbe.Replace(CPrelude.FaultProbeMarker, names.Global(new GlobalId(i)));
                break;
            }
        }

        return text.Replace("    " + CPrelude.FaultProbeCallMarker + "\n", probed);
    }

    private static bool TakesFrames(Module module, FunctionId handler) =>
        module.Functions[handler.Index].Params.Count > MessageAndPosition;

    private static string PanicDispatch(Module module, CNames names, FunctionId handler, bool captures)
    {
        FunctionDecl function = module.Functions[handler.Index];
        string slice = CTypes.Spell(module, names, module.Params[function.Params.Start].Type);
        StringBuilder text = new StringBuilder("static ").Append(captures ? "CD_NOINLINE " : string.Empty)
            .Append("noreturn void cd_panic(const uint8_t* msg, int32_t msg_len, const char* file, int32_t line)\n{\n")
            .Append("    ").Append(slice).Append(" message = { msg, msg_len };\n")
            .Append("    ").Append(slice).Append(" path = { (const uint8_t*)file, (int32_t)__builtin_strlen(file) };\n");
        string arguments = "message, path, line";
        if (TakesFrames(module, handler))
        {
            string frames = CTypes.Spell(module, names, module.Params[function.Params.Start + MessageAndPosition].Type);
            if (captures)
            {
                text.Append("    cd_panic_site = (uintptr_t)__builtin_return_address(0);\n")
                    .Append("    uintptr_t captured[CD_STACK_CAPACITY];\n")
                    .Append("    int32_t count = cd_stack_offsets(captured);\n")
                    .Append("    ").Append(frames).Append(" returned = { captured, count };\n");
            }
            else
            {
                text.Append("    ").Append(frames).Append(" returned = { 0, 0 };\n");
            }

            arguments += ", returned";
        }

        return text.Append("    ").Append(names.Function(handler)).Append('(').Append(arguments).Append(");\n    __builtin_trap();\n}\n").ToString();
    }

    private static string BuildIdConstant(Module module, bool captured)
    {
        string high = captured ? "0x" + BuildIdHighPlaceholder + "ULL" : "0";
        string low = captured ? "0x" + BuildIdLowPlaceholder + "ULL" : "0";
        return module.Target is { NativeInt128: false }
            ? "static const cd_u128 cd_build_id = { " + low + ", " + high + " };\n"
            : "static const cd_u128 cd_build_id = ((cd_u128)" + high + " << 64) | " + low + ";\n";
    }

    private static bool UsesInt128(Module module)
    {
        foreach (TypeNode node in module.Types)
        {
            if (node.Kind is TypeKind.I128 or TypeKind.U128)
            {
                return true;
            }
        }

        return false;
    }

    private static bool UsesF16(Module module)
    {
        foreach (TypeNode node in module.Types)
        {
            if (node.Kind == TypeKind.F16)
            {
                return true;
            }
        }

        return false;
    }

    private static bool UsesLinkageMarkers(Module module) =>
        module.Functions.Any(f => !f.Section.IsNone || f is { Linkage: LinkageKind.Export, ExportWeak: true })
        || module.Globals.Any(g => !g.Section.IsNone || g is { Linkage: LinkageKind.Export, ExportWeak: true });

    private static string GlobalText(Module module, CNames names, CEmitState state, GlobalId id, bool exportMarker)
    {
        GlobalDecl global = module.Globals[id.Index];
        string type = CTypes.Spell(module, names, global.Type);
        string name = names.Global(id);
        if (global is { Linkage: LinkageKind.Extern, Mutable: false, Origin.Kind: OriginKind.CHeader })
        {
            return string.Empty;
        }

        if (global.Linkage == LinkageKind.Extern)
        {
            return "extern " + type + " " + name + ";\n";
        }

        string section = global.Section.IsNone ? string.Empty
            : (global.Mutable ? "CD_SECTION_DATA(" : "CD_SECTION_RODATA(") + CConstants.Quote(module.Text(global.Section)) + ") ";
        string storage = (exportMarker && global.Linkage == LinkageKind.Export ? "CD_EXPORT " : string.Empty)
            + (global.Linkage == LinkageKind.Export && global.ExportWeak ? "CD_WEAK " : string.Empty)
            + section
            + (global.Linkage == LinkageKind.Internal ? "static " : string.Empty)
            + (global.ThreadLocal ? "_Thread_local " : string.Empty)
            + (global.Alignment > 0 && global.Alignment > CLayout.AlignmentOf(module, global.Type) ? "_Alignas(" + global.Alignment + ") " : string.Empty);
        string init = global.Initializer.IsNone ? string.Empty : " = " + CConstants.Slot(module, names, state, global.Initializer, global.Type);
        return storage + type + " " + name + init + ";\n";
    }
}
