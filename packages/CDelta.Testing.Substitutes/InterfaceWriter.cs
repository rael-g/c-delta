using Std;

namespace CDelta.Testing.Substitutes;

static class InterfaceWriter
{
    public static void Write(TypeInfo substitute, TypeInfo target, int history, int rules, ref SourceOutput sources, DiagnosticOutput diagnostics)
    {
        var methods = new List<MethodInfo>(Builtin.ComptimeAllocator);
        Collect(target, ref methods);
        if (!Accepts(target, methods.AsSpan(), diagnostics))
        {
            methods.Dispose();
            return;
        }

        var types = new StringBuilder(Builtin.ComptimeAllocator);
        var members = new StringBuilder(Builtin.ComptimeAllocator);
        var whenView = new StringBuilder(Builtin.ComptimeAllocator);
        var receivedView = new StringBuilder(Builtin.ComptimeAllocator);
        bool written = true;
        for (int i = 0; i < methods.Count(); i++)
        {
            var method = methods[i];
            string slot = SlotName(methods.AsSpan(), i);
            written = written && SlotWriter.WriteTypes(ref types, slot, method, history, rules);
            written = written && SlotWriter.WriteMethod(ref members, slot, Text.FromUtf8(method.Name).Value, method);
            whenView.Append($"public {slot}When {slot};\n");
            receivedView.Append($"public {slot}Received {slot};\n");
        }

        if (!written)
        {
            diagnostics.Report("SUB0001"u8, Severity.Error, substitute.Location, "a member of the interface has a type a substitute cannot write"u8);
        }
        else
        {
            var text = new StringBuilder(Builtin.ComptimeAllocator);
            text.Append("using System.Diagnostics.CodeAnalysis;\nusing System.Runtime.CompilerServices;\nusing CDelta.Testing.Substitutes;\nusing Std;\n");
            if (substitute.Namespace.Length > 0) text.Append($"namespace {Text.FromUtf8(substitute.Namespace).Value};\n");
            Nesting.Open(ref text, substitute);
            text.Append($"unsafe partial struct {Text.FromUtf8(substitute.Name).Value} : ");
            TypeNames.Write(ref text, target);
            text.Append($"\n{{\npublic struct WhenView\n{{\n{whenView.AsString()}}}\npublic struct ReceivedView\n{{\n{receivedView.AsString()}}}\npublic WhenView When;\npublic ReceivedView Received;\n{types.AsString()}{members.AsString()}}}\n");
            Nesting.Close(ref text, substitute);
            sources.Add(Nesting.FileName(substitute), text.AsString());
            text.Dispose();
        }

        types.Dispose();
        members.Dispose();
        whenView.Dispose();
        receivedView.Dispose();
        methods.Dispose();
    }

    private static void Collect(TypeInfo type, ref List<MethodInfo> methods)
    {
        foreach (var inherited in type.Interfaces) Collect(inherited, ref methods);
        foreach (var method in type.Methods) methods.Add(method);
    }

    private static bool Accepts(TypeInfo target, Span<MethodInfo> methods, DiagnosticOutput diagnostics)
    {
        bool accepted = true;
        foreach (var generic in target.GenericMethods)
        {
            diagnostics.Report("SUB0001"u8, Severity.Error, generic.Location, "a substitute cannot implement a generic method"u8);
            accepted = false;
        }

        foreach (var method in methods)
        {
            if (method.IsStatic)
            {
                diagnostics.Report("SUB0001"u8, Severity.Error, method.Location, "a substitute cannot implement a static member"u8);
                accepted = false;
            }
            else if (IsReserved(method.Name))
            {
                diagnostics.Report("SUB0001"u8, Severity.Error, method.Location, "a member of that name collides with a member of the substitute"u8);
                accepted = false;
            }
        }

        return accepted;
    }

    private static bool IsReserved(ReadOnlySpan<byte> name)
        => Mem.Eql(name, "When"u8) || Mem.Eql(name, "Received"u8) || Mem.Eql(name, "Api"u8)
            || Mem.Eql(name, "Context"u8) || Mem.Eql(name, "Init"u8) || Mem.Eql(name, "Dispose"u8);

    private static string SlotName(Span<MethodInfo> methods, int index)
    {
        int earlier = 0;
        for (int i = 0; i < index; i++)
        {
            if (Mem.Eql(methods[i].Name, methods[index].Name)) earlier++;
        }

        string name = Text.FromUtf8(methods[index].Name).Value;
        if (earlier == 0) return name;
        var text = new StringBuilder(Builtin.ComptimeAllocator);
        text.Append($"{name}{earlier + 1}");
        return text.AsString();
    }
}
