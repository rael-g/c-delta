using CDelta.Ir;
using Microsoft.CodeAnalysis;

namespace CDelta.Frontend.CSharp;

internal static class ComparerBodies
{
    private const string EqualsMember = "Equals";

    public static Body Lower(Module module, FunctionId function, IMethodSymbol member)
    {
        FunctionDecl declaration = module.Functions[function.Index];
        var body = new Body();
        var builder = new FunctionBuilder(module, body);
        var parameters = new List<LocalId>();
        for (int i = 0; i < declaration.Params.Count; i++)
        {
            ParamDecl parameter = module.Params[declaration.Params.Start + i];
            parameters.Add(builder.NewLocal(module.Text(parameter.Name), parameter.Type, LocalKind.Param, SourceSpan.None));
        }

        builder.SetBlock(builder.NewBlock());
        List<OperandId> compared = [.. parameters.Skip(1).Select(local => builder.Copy(builder.LocalPlace(local)))];
        string intrinsic = member.Name == EqualsMember ? IrTyper.ValueEqlIntrinsic : IrTyper.ValueHashIntrinsic;
        LocalId result = builder.NewLocal(null, declaration.Return, LocalKind.Temp, SourceSpan.None);
        builder.Assign(builder.LocalPlace(result), builder.Intrinsic(intrinsic, compared), SourceSpan.None);
        builder.Return(builder.Copy(builder.LocalPlace(result)), SourceSpan.None);
        return body;
    }
}
