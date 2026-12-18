using System.Text.Json.Nodes;
using CDelta.Editor.Protocol;
using CDelta.Toolchain;

namespace CDelta.Cli;

internal sealed class LanguageServer(IProcessRunner runner, Stream input, Stream output)
{
    private const string CompletionTrigger = ".";
    private const string SignatureTrigger = "(";
    private const string SignatureRetrigger = ",";
    private const string QuickFixKind = "quickfix";
    private const string RefactorKind = "refactor";
    private const string FormattingFirstTrigger = "}";
    private const string FormattingSemicolonTrigger = ";";
    private const string FormattingNewlineTrigger = "\n";
    private const int RequestRefused = -32803;
    private const int FullSynchronization = 1;
    private const int UnknownMethod = -32601;
    private const string Source = "cdc";
    private const int InvalidParams = -32602;
    private const int InfoMessage = 3;

    private readonly LanguageChannel _channel = new(input, output);
    private readonly ProjectCheck _check = new(runner);
    private readonly Dictionary<string, string> _open = new(StringComparer.Ordinal);
    private readonly Dictionary<string, HashSet<string>> _published = new(StringComparer.Ordinal);
    private readonly EditorClient _editor = new(Environment.GetEnvironmentVariable, AppContext.BaseDirectory, message => Console.Error.WriteLine(message));
    private readonly CdcProcesses _processes = new();
    private readonly object _writing = new();
    private bool _shutDown;

    public int Run()
    {
        while (_channel.Read() is { } message)
        {
            string? method = message["method"]?.GetValue<string>();
            JsonNode? id = message["id"]?.DeepClone();
            JsonNode? parameters = message["params"];
            switch (method)
            {
                case "initialize":
                    Reply(id, new JsonObject
                    {
                        ["capabilities"] = new JsonObject
                        {
                            ["textDocumentSync"] = new JsonObject { ["openClose"] = true, ["change"] = FullSynchronization, ["save"] = true },
                            ["completionProvider"] = new JsonObject { ["triggerCharacters"] = new JsonArray(CompletionTrigger), ["resolveProvider"] = true },
                            ["codeLensProvider"] = new JsonObject { ["resolveProvider"] = false },
                            ["executeCommandProvider"] = new JsonObject
                            {
                                ["commands"] = new JsonArray(LensCommands.Run, LensCommands.Debug, LensCommands.Test, LensCommands.DebugTest),
                            },
                            ["hoverProvider"] = true,
                            ["signatureHelpProvider"] = new JsonObject
                            {
                                ["triggerCharacters"] = new JsonArray(SignatureTrigger, SignatureRetrigger),
                            },
                            ["definitionProvider"] = true,
                            ["typeDefinitionProvider"] = true,
                            ["referencesProvider"] = true,
                            ["documentHighlightProvider"] = true,
                            ["renameProvider"] = new JsonObject { ["prepareProvider"] = true },
                            ["codeActionProvider"] = new JsonObject
                            {
                                ["codeActionKinds"] = new JsonArray(QuickFixKind, RefactorKind),
                                ["resolveProvider"] = true,
                            },
                            ["documentFormattingProvider"] = true,
                            ["documentRangeFormattingProvider"] = true,
                            ["documentOnTypeFormattingProvider"] = new JsonObject
                            {
                                ["firstTriggerCharacter"] = FormattingFirstTrigger,
                                ["moreTriggerCharacter"] = new JsonArray(FormattingSemicolonTrigger, FormattingNewlineTrigger),
                            },
                        },
                        ["serverInfo"] = new JsonObject { ["name"] = Source },
                    });
                    break;
                case "shutdown":
                    _shutDown = true;
                    Reply(id, null);
                    break;
                case "exit":
                    _processes.StopAll();
                    _editor.Dispose();
                    return _shutDown ? 0 : 1;
                case "textDocument/completion" or "textDocument/hover" or "textDocument/signatureHelp"
                    or "textDocument/definition" or "textDocument/typeDefinition" or "textDocument/references"
                    or "textDocument/documentHighlight" or "textDocument/formatting" or "textDocument/rangeFormatting"
                    or "textDocument/onTypeFormatting" or "textDocument/codeAction" or "textDocument/codeLens":
                    Reply(id, Forward(method, parameters!, out _));
                    break;
                case "workspace/executeCommand":
                    Execute(id, parameters!);
                    break;
                case "codeAction/resolve":
                    JsonNode action = parameters!.DeepClone();
                    action["textDocument"] = new JsonObject { ["uri"] = parameters["data"]?["uri"]?.DeepClone() };
                    string? declined = null;
                    JsonNode? resolvedAction = parameters["data"]?["uri"] is null ? null : Forward(method, action, out declined);
                    if (declined is null)
                    {
                        Reply(id, resolvedAction ?? parameters.DeepClone());
                    }
                    else
                    {
                        Refuse(id, declined);
                    }

                    break;
                case "textDocument/prepareRename" or "textDocument/rename":
                    JsonNode? renamed = Forward(method, parameters!, out string? refusal);
                    if (refusal is null)
                    {
                        Reply(id, renamed);
                    }
                    else
                    {
                        Refuse(id, refusal);
                    }

                    break;
                case "completionItem/resolve":
                    Reply(id, _editor.Request(method, parameters) ?? parameters!.DeepClone());
                    break;
                case "textDocument/didOpen":
                    Edited(parameters!, parameters!["textDocument"]!["text"]!.GetValue<string>(), true);
                    break;
                case "textDocument/didChange":
                    Edited(parameters!, parameters!["contentChanges"]!.AsArray()[^1]!["text"]!.GetValue<string>(), false);
                    break;
                case "textDocument/didSave":
                    string saved = PathOf(parameters!);
                    Analyze(saved, true);
                    break;
                case "textDocument/didClose":
                    string closed = PathOf(parameters!);
                    _open.Remove(closed);
                    Analyze(closed, false);
                    break;
                default:
                    if (method is not null && id is not null)
                    {
                        Send(new JsonObject { ["id"] = id, ["error"] = new JsonObject { ["code"] = UnknownMethod, ["message"] = method } });
                    }

                    break;
            }
        }

        return 1;
    }

    private JsonNode? Forward(string method, JsonNode parameters, out string? refusal)
    {
        refusal = null;
        string document = PathOf(parameters);
        string? owner = ProjectCheck.ProjectOf(document);
        if (owner is not null && !ProjectCheck.IsCDelta(owner))
        {
            return null;
        }

        string key = owner ?? document;
        if (_check.Inputs(key) is not { } inputs)
        {
            return null;
        }

        _editor.Synchronize(key, WorkspaceMessage.ToJson(key, inputs, _open));

        JsonNode request = parameters.DeepClone();
        request["workspace"] = key;
        return _editor.Request(method, request, out refusal);
    }

    private void Execute(JsonNode? id, JsonNode parameters)
    {
        string command = parameters["command"]?.GetValue<string>() ?? string.Empty;
        if (!LensCommandRunner.Handles(command))
        {
            Fail(id, UnknownMethod, command);
            return;
        }

        var runner = new LensCommandRunner(_processes.Start);
        var arguments = parameters["arguments"] as JsonArray;
        Task.Run(() =>
        {
            try
            {
                Reply(id, runner.Execute(command, arguments, Log));
            }
            catch (ArgumentException exception)
            {
                Fail(id, InvalidParams, exception.Message);
            }
            catch (Exception exception) when (exception is System.ComponentModel.Win32Exception or IOException or InvalidOperationException)
            {
                Fail(id, RequestRefused, exception.Message);
            }
        });
    }

    private void Log(string line) => Send(new JsonObject
    {
        ["method"] = "window/logMessage",
        ["params"] = new JsonObject { ["type"] = InfoMessage, ["message"] = line },
    });

    private void Fail(JsonNode? id, int code, string message) =>
        Send(new JsonObject { ["id"] = id?.DeepClone(), ["error"] = new JsonObject { ["code"] = code, ["message"] = message } });

    private void Send(JsonObject message)
    {
        lock (_writing)
        {
            _channel.Write(message);
        }
    }

    private static string PathOf(JsonNode parameters) => new Uri(parameters["textDocument"]!["uri"]!.GetValue<string>()).LocalPath;

    private void Refuse(JsonNode? id, string message) =>
        Send(new JsonObject { ["id"] = id, ["error"] = new JsonObject { ["code"] = RequestRefused, ["message"] = message } });

    private void Reply(JsonNode? id, JsonNode? result) => Send(new JsonObject { ["id"] = id, ["result"] = result });

    private void Edited(JsonNode parameters, string text, bool opened)
    {
        string path = PathOf(parameters);
        _open[path] = text;
        Analyze(path, opened);
    }

    private void Analyze(string document, bool reload)
    {
        string? owner = ProjectCheck.ProjectOf(document);
        if (owner is not null && !ProjectCheck.IsCDelta(owner))
        {
            return;
        }

        string project = owner ?? document;
        if (reload && owner is not null)
        {
            _check.Forget(owner);
        }

        ILookup<string, EditorDiagnostic> found = _check.Run(owner, document, _open).ToLookup(item => item.Path, StringComparer.Ordinal);
        HashSet<string> before = _published.GetValueOrDefault(project) ?? [];
        HashSet<string> reported = [.. found.Select(group => group.Key)];
        foreach (string path in reported.Union(before).Append(document).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal))
        {
            Publish(path, found[path]);
        }

        _published[project] = reported;
    }

    private void Publish(string path, IEnumerable<EditorDiagnostic> diagnostics)
    {
        var items = new JsonArray();
        foreach (EditorDiagnostic item in diagnostics)
        {
            items.Add(new JsonObject
            {
                ["range"] = new JsonObject { ["start"] = Position(item, 0), ["end"] = Position(item, 1) },
                ["severity"] = item.Severity,
                ["code"] = item.Code,
                ["source"] = Source,
                ["message"] = item.Message,
            });
        }

        Send(new JsonObject
        {
            ["method"] = "textDocument/publishDiagnostics",
            ["params"] = new JsonObject { ["uri"] = new Uri(path).AbsoluteUri, ["diagnostics"] = items },
        });
    }

    private static JsonObject Position(EditorDiagnostic item, int width) => new()
    {
        ["line"] = Math.Max(item.Line - 1, 0),
        ["character"] = Math.Max(item.Column - 1, 0) + width,
    };
}
