using Std;

namespace CDelta.Testing.Substitutes;

static class TableWriter
{
    public static void Write(TypeInfo substitute, TypeInfo target, int history, int rules, int capacity, ref SourceOutput sources, DiagnosticOutput diagnostics)
    {
        var types = new StringBuilder(Builtin.ComptimeAllocator);
        var members = new StringBuilder(Builtin.ComptimeAllocator);
        var whenView = new StringBuilder(Builtin.ComptimeAllocator);
        var receivedView = new StringBuilder(Builtin.ComptimeAllocator);
        var statics = new StringBuilder(Builtin.ComptimeAllocator);
        var api = new StringBuilder(Builtin.ComptimeAllocator);
        var init = new StringBuilder(Builtin.ComptimeAllocator);
        var dispose = new StringBuilder(Builtin.ComptimeAllocator);
        var taken = new StringBuilder(Builtin.ComptimeAllocator);
        var checks = new StringBuilder(Builtin.ComptimeAllocator);
        bool written = true;
        bool accepted = true;
        bool pooled = false;
        foreach (var field in target.Fields)
        {
            if (field.Type.Kind != TypeKind.FunctionPointer) continue;
            if (IsReserved(field.Name))
            {
                diagnostics.Report("SUB0001"u8, Severity.Error, field.Location, "a member of that name collides with a member of the substitute"u8);
                accepted = false;
                continue;
            }

            var method = field.Type.Invoke();
            string slot = Text.FromUtf8(field.Name).Value;
            written = written && SlotWriter.WriteTypes(ref types, slot, method, history, rules);
            written = written && SlotWriter.WriteMethod(ref members, slot, slot, method);
            whenView.Append($"public {slot}When {slot};\n");
            receivedView.Append($"public {slot}Received {slot};\n");
            if (HasWayBack(target, method))
            {
                api.Append($"Table.{slot} = &{slot}Thunk;\n");
                Thunk(ref statics, slot, Join(slot, "Thunk"), "Unsafe.AsRef<#SELF>((void*)arg0)", method);
            }
            else
            {
                pooled = true;
                Pooled(ref statics, ref init, ref dispose, ref taken, ref checks, slot, method, capacity);
            }
        }

        if (!accepted)
        {
        }
        else if (!written)
        {
            diagnostics.Report("SUB0001"u8, Severity.Error, substitute.Location, "a field of the table has a type a substitute cannot write"u8);
        }
        else
        {
            var text = new StringBuilder(Builtin.ComptimeAllocator);
            text.Append("using System.Diagnostics.CodeAnalysis;\nusing System.Runtime.CompilerServices;\nusing CDelta.Testing.Substitutes;\nusing Std;\n");
            if (substitute.Namespace.Length > 0) text.Append($"namespace {Text.FromUtf8(substitute.Namespace).Value};\n");
            Nesting.Open(ref text, substitute);
            text.Append($"unsafe partial struct {Text.FromUtf8(substitute.Name).Value}\n{{\npublic ");
            TypeNames.Write(ref text, target);
            text.Append(" Table;\n");
            text.Append($"public struct WhenView\n{{\n{whenView.AsString()}}}\npublic struct ReceivedView\n{{\n{receivedView.AsString()}}}\npublic WhenView When;\npublic ReceivedView Received;\n{taken.AsString()}");
            text.Append("public ");
            TypeNames.Write(ref text, target);
            text.Append($"* Api()\n{{\n{checks.AsString()}{api.AsString()}return (");
            TypeNames.Write(ref text, target);
            text.Append("*)Unsafe.AsPointer(ref Table);\n}\npublic void* Context() => Unsafe.AsPointer(ref this);\n");
            if (pooled)
            {
                text.Append($"public void Init()\n{{\nvoid* self = Unsafe.AsPointer(ref this);\n{init.AsString()}}}\npublic void Dispose()\n{{\n{dispose.AsString()}}}\n");
            }

            text.Append($"{statics.AsString()}{types.AsString()}{members.AsString()}}}\n");
            Nesting.Close(ref text, substitute);
            text.Replace("#SELF", Text.FromUtf8(substitute.Name).Value);
            sources.Add(Nesting.FileName(substitute), text.AsString());
            text.Dispose();
        }

        checks.Dispose();
        taken.Dispose();
        dispose.Dispose();
        init.Dispose();
        api.Dispose();
        statics.Dispose();
        receivedView.Dispose();
        whenView.Dispose();
        members.Dispose();
        types.Dispose();
    }

    private static string Join(string slot, string suffix, string tail = "")
    {
        var text = new StringBuilder(Builtin.ComptimeAllocator);
        text.Append($"{slot}{suffix}{tail}");
        return text.AsString();
    }

    private static bool HasWayBack(TypeInfo target, MethodInfo method)
    {
        if (method.Parameters.Length == 0) return false;
        var first = method.Parameters[0].Type;
        if (first.Kind != TypeKind.Pointer) return false;
        var element = first.Element();
        return element.Kind == TypeKind.Void || element == target;
    }

    private static bool IsReserved(ReadOnlySpan<byte> name)
        => Mem.Eql(name, "When"u8) || Mem.Eql(name, "Received"u8) || Mem.Eql(name, "Api"u8)
            || Mem.Eql(name, "Context"u8) || Mem.Eql(name, "Init"u8) || Mem.Eql(name, "Dispose"u8)
            || Mem.Eql(name, "Table"u8);

    private static void Pooled(ref StringBuilder statics, ref StringBuilder init, ref StringBuilder dispose, ref StringBuilder taken, ref StringBuilder checks, string slot, MethodInfo method, int capacity)
    {
        var number = new StringBuilder(Builtin.ComptimeAllocator);
        number.Append($"{capacity}");
        string count = number.AsString();
        statics.Append($"[InlineArray({count})]\npublic struct {slot}Pool\n{{\npublic nint Item;\n}}\npublic static {slot}Pool {slot}Live;\n");
        statics.Append($"static ref #SELF {slot}Owner(int index)\n{{\nnint owner = {slot}Live[index];\nif (owner == 0) Failure.Released(\"{slot}\"u8);\nreturn ref Unsafe.AsRef<#SELF>((void*)owner);\n}}\n");
        taken.Append($"public int {slot}Taken;\n");
        checks.Append($"if ({slot}Taken == 0) Failure.Released(\"{slot}\"u8);\n");
        init.Append($"{{\nint index = -1;\nfor (int i = 0; i < {count}; i++)\n{{\nif ({slot}Live[i] == 0)\n{{\nindex = i;\nbreak;\n}}\n}}\nif (index < 0) Failure.PoolFull(\"{slot}\"u8, {count});\n{slot}Live[index] = (nint)self;\n{slot}Taken = index + 1;\nswitch (index)\n{{\n");
        dispose.Append($"if ({slot}Taken > 0)\n{{\n{slot}Live[{slot}Taken - 1] = 0;\n{slot}Taken = 0;\n}}\n");
        for (int i = 0; i < capacity; i++)
        {
            number.Clear();
            number.Append($"{i}");
            string at = number.AsString();
            var owner = new StringBuilder(Builtin.ComptimeAllocator);
            owner.Append($"{slot}Owner({at})");
            Thunk(ref statics, slot, Join(slot, "Thunk", at), owner.AsString(), method);
            owner.Dispose();
            init.Append($"case {at}:\nTable.{slot} = &{slot}Thunk{at};\nbreak;\n");
        }

        init.Append("}\n}\n");
        number.Dispose();
    }

    private static void Thunk(ref StringBuilder statics, string slot, string name, string owner, MethodInfo method)
    {
        var signature = new StringBuilder(Builtin.ComptimeAllocator);
        var arguments = new StringBuilder(Builtin.ComptimeAllocator);
        var returnType = new StringBuilder(Builtin.ComptimeAllocator);
        TypeNames.Write(ref returnType, method.ReturnType);
        bool first = true;
        foreach (var parameter in method.Parameters)
        {
            string parameterName = Text.FromUtf8(parameter.Name).Value;
            if (!first)
            {
                signature.Append(", ");
                arguments.Append(", ");
            }

            first = false;
            TypeNames.Write(ref signature, parameter.Type);
            signature.Append($" {parameterName}");
            arguments.Append(parameterName);
        }

        bool isVoid = method.ReturnType.Kind == TypeKind.Void;
        var block = new StringBuilder(Builtin.ComptimeAllocator);
        block.Append(isVoid ? "static void @NAME(@SIGNATURE) => @OWNER.@S(@ARGUMENTS);\n" : "static @R @NAME(@SIGNATURE) => @OWNER.@S(@ARGUMENTS);\n");
        block.Replace("@SIGNATURE", signature.AsString());
        block.Replace("@ARGUMENTS", arguments.AsString());
        block.Replace("@OWNER", owner);
        block.Replace("@NAME", name);
        block.Replace("@R", returnType.AsString());
        block.Replace("@S", slot);
        statics.Append(block.AsString());
        block.Dispose();
        returnType.Dispose();
        arguments.Dispose();
        signature.Dispose();
    }
}
