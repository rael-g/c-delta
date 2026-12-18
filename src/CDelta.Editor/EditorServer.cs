using System.Text.Json.Nodes;
using CDelta.Editor.Protocol;
using CDelta.Frontend.CSharp;

namespace CDelta.Editor;

internal sealed class EditorServer(Stream input, Stream output)
{
    private const int UnknownMethod = -32601;
    private const int RequestFailed = -32803;

    private readonly LanguageChannel _channel = new(input, output);
    private readonly Dictionary<string, EditorWorkspace> _workspaces = new(StringComparer.Ordinal);
    private readonly CompletionHandler _completion = new();
    private readonly CodeActionHandler _actions = new();
    private bool _shutDown;

    public int Run()
    {
        while (_channel.Read() is { } message)
        {
            string? method = message["method"]?.GetValue<string>();
            JsonNode? id = message["id"]?.DeepClone();
            JsonNode? parameters = message["params"];
            if (method == "exit")
            {
                return _shutDown ? 0 : 1;
            }

            if (method is null)
            {
                continue;
            }

            try
            {
                Handle(method, id, parameters);
            }
            catch (RequestRefusedException refusal)
            {
                if (id is not null)
                {
                    _channel.Write(new JsonObject { ["id"] = id, ["error"] = new JsonObject { ["code"] = RefusalCode.Refused, ["message"] = refusal.Message } });
                }
            }
            catch (Exception exception) when (exception is not OutOfMemoryException)
            {
                Console.Error.WriteLine(exception);
                if (id is not null)
                {
                    _channel.Write(new JsonObject { ["id"] = id, ["error"] = new JsonObject { ["code"] = RequestFailed, ["message"] = exception.Message } });
                }
            }
        }

        return 1;
    }

    private void Handle(string method, JsonNode? id, JsonNode? parameters)
    {
        switch (method)
        {
            case WorkspaceMessage.Method:
                (string workspace, BindingInputs inputs) = WorkspaceMessage.FromJson(parameters!);
                if (!_workspaces.TryGetValue(workspace, out EditorWorkspace? known))
                {
                    known = new EditorWorkspace();
                    _workspaces.Add(workspace, known);
                }

                known.Update(inputs);
                break;
            case "shutdown":
                _shutDown = true;
                Reply(id, null);
                break;
            case "textDocument/completion":
                Reply(id, _completion.Complete(Find(parameters!), parameters!));
                break;
            case "completionItem/resolve":
                Reply(id, _completion.Resolve(parameters!));
                break;
            case "textDocument/hover":
                Reply(id, HoverHandler.Hover(Find(parameters!), parameters!));
                break;
            case "textDocument/signatureHelp":
                Reply(id, SignatureHelpHandler.Help(Find(parameters!), parameters!));
                break;
            case "textDocument/definition":
                Reply(id, NavigationHandler.Definition(Find(parameters!), parameters!));
                break;
            case "textDocument/typeDefinition":
                Reply(id, NavigationHandler.TypeDefinition(Find(parameters!), parameters!));
                break;
            case "textDocument/references":
                Reply(id, NavigationHandler.References(Find(parameters!), parameters!));
                break;
            case "textDocument/documentHighlight":
                Reply(id, NavigationHandler.Highlights(Find(parameters!), parameters!));
                break;
            case "textDocument/prepareRename":
                Reply(id, RenameHandler.Prepare(Find(parameters!), parameters!));
                break;
            case "textDocument/rename":
                Reply(id, RenameHandler.Rename(Find(parameters!), parameters!));
                break;
            case FormatMessage.Method:
                Reply(id, FormatMessage.Result(SourceFormatter.Format(FormatMessage.Path(parameters!), FormatMessage.Text(parameters!))));
                break;
            case "textDocument/codeAction":
                Reply(id, _actions.List(Find(parameters!), parameters!));
                break;
            case "codeAction/resolve":
                Reply(id, _actions.Resolve(Find(parameters!), parameters!));
                break;
            case "textDocument/codeLens":
                Reply(id, CodeLensHandler.Lenses(Find(parameters!), parameters!));
                break;
            case "textDocument/formatting":
                Reply(id, FormattingHandler.Document(Find(parameters!)));
                break;
            case "textDocument/rangeFormatting":
                Reply(id, FormattingHandler.Range(Find(parameters!), parameters!));
                break;
            case "textDocument/onTypeFormatting":
                Reply(id, FormattingHandler.OnType(Find(parameters!), parameters!));
                break;
            default:
                if (id is not null)
                {
                    _channel.Write(new JsonObject { ["id"] = id, ["error"] = new JsonObject { ["code"] = UnknownMethod, ["message"] = method } });
                }

                break;
        }
    }

    private Microsoft.CodeAnalysis.Document? Find(JsonNode parameters)
    {
        string path = new Uri(parameters["textDocument"]!["uri"]!.GetValue<string>()).LocalPath;
        return _workspaces.GetValueOrDefault(parameters["workspace"]?.GetValue<string>() ?? string.Empty)?.Find(path);
    }

    private void Reply(JsonNode? id, JsonNode? result) => _channel.Write(new JsonObject { ["id"] = id, ["result"] = result });
}
