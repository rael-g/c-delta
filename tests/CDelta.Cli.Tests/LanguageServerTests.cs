using System.Text.Json.Nodes;
using CDelta.Editor.Protocol;
using CDelta.Toolchain;

namespace CDelta.Cli.Tests;

[Collection("console")]
public sealed class LanguageServerTests
{
    private const int Clean = 0;
    private const int Unclean = 1;
    private const int UnknownMethod = -32601;
    private const string Broken = "static class Program { static int Main() => missing; }";
    private const string Fixed = "static class Program { static int Main()   =>   0; }";

    [Fact]
    public void TheDiagnosticsOfASourceFollowItsEditsAndRequestsGoToTheEditor()
    {
        using var workspace = new Workspace();
        workspace.Project("app.csproj");
        string source = workspace.Write("Program.csz", Fixed + "\n");
        string uri = new Uri(source).AbsoluteUri;
        JsonObject document = new() { ["uri"] = uri };
        JsonObject position = new() { ["line"] = 0, ["character"] = Fixed.IndexOf("Main", StringComparison.Ordinal) };

        (int status, List<JsonObject> sent) = Serve(
            Message(1, "initialize", []),
            Message(null, "textDocument/didOpen", new JsonObject { ["textDocument"] = new JsonObject { ["uri"] = uri, ["text"] = Broken } }),
            Message(null, "textDocument/didChange", new JsonObject { ["textDocument"] = document.DeepClone(), ["contentChanges"] = new JsonArray(new JsonObject { ["text"] = Fixed }) }),
            Message(2, "textDocument/hover", new JsonObject { ["textDocument"] = document.DeepClone(), ["position"] = position.DeepClone() }),
            Message(3, "textDocument/formatting", new JsonObject { ["textDocument"] = document.DeepClone(), ["options"] = new JsonObject { ["tabSize"] = 4, ["insertSpaces"] = true } }),
            Message(4, "workspace/symbol", []),
            Message(null, "textDocument/didClose", new JsonObject { ["textDocument"] = document.DeepClone() }),
            Message(5, "shutdown", []),
            Message(null, "exit", []));

        Assert.Equal(Clean, status);
        Assert.True(Reply(sent, 1)["result"]!["capabilities"]!["documentFormattingProvider"]!.GetValue<bool>());
        List<JsonArray> published = [.. sent.Where(message => message["method"]?.GetValue<string>() == "textDocument/publishDiagnostics" && message["params"]!["uri"]!.GetValue<string>() == uri).Select(message => message["params"]!["diagnostics"]!.AsArray())];
        Assert.Contains(published[0], item => item!["code"]!.GetValue<string>() == "CS0103");
        Assert.Empty(published[1]);
        Assert.Contains("Main", Reply(sent, 2)["result"]!.ToJsonString(), StringComparison.Ordinal);
        Assert.NotEmpty(Reply(sent, 3)["result"]!.AsArray());
        Assert.Equal(UnknownMethod, Reply(sent, 4)["error"]!["code"]!.GetValue<int>());
    }

    [Fact]
    public void AnExitWithoutShutdownIsAFailure()
    {
        (int status, _) = Serve(Message(null, "exit", []));

        Assert.Equal(Unclean, status);
    }

    [Fact]
    public void FormatRewritesAnUnformattedFileAndCheckOnlyNamesIt()
    {
        using var workspace = new Workspace();
        string source = workspace.Write("Program.csz", "static class Program { static int Main()   =>   0; }\n");

        CliResult checking = Cli.RunIn(workspace.Root, "fmt", "--check");
        CliResult writing = Cli.RunIn(workspace.Root, "format");
        CliResult again = Cli.RunIn(workspace.Root, "fmt", "--check", source);

        Assert.Equal(Unclean, checking.Status);
        Assert.Contains("Program.csz", checking.Output, StringComparison.Ordinal);
        Assert.Equal(Clean, writing.Status);
        Assert.Contains("static int Main() => 0;", File.ReadAllText(source), StringComparison.Ordinal);
        Assert.Equal(Clean, again.Status);
        Assert.Equal(string.Empty, again.Output);
    }

    private static JsonObject Message(int? id, string method, JsonObject parameters)
    {
        var message = new JsonObject { ["method"] = method, ["params"] = parameters };
        if (id is { } number)
        {
            message["id"] = number;
        }

        return message;
    }

    private static JsonObject Reply(List<JsonObject> sent, int id) => sent.Single(message => message["id"]?.GetValue<int>() == id);

    private static (int Status, List<JsonObject> Sent) Serve(params JsonObject[] messages)
    {
        using var input = new MemoryStream();
        var writer = new LanguageChannel(Stream.Null, input);
        foreach (JsonObject message in messages)
        {
            writer.Write(message);
        }

        input.Position = 0;
        using var output = new MemoryStream();
        int status = new LanguageServer(new ProcessRunner(), input, output).Run();
        output.Position = 0;
        var reader = new LanguageChannel(output, Stream.Null);
        var sent = new List<JsonObject>();
        while (reader.Read() is { } reply)
        {
            sent.Add(reply);
        }

        return (status, sent);
    }
}
