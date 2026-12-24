"use strict";

const childProcess = require("child_process");
const fs = require("fs");
const vscode = require("vscode");
const { frame, reader } = require("./channel");
const { exitMessage } = require("./failure");

const sdkName = "CDelta.Sdk";
const projectPattern = "**/*.csproj";
const buildOutput = "**/{bin,obj,artifacts}/**";
const protocolSeverityBase = 1;
const initializeRequest = 1;
const shutdownRequest = 2;
const firstFeatureRequest = 3;
const languageId = "cdelta";
const sourceSelector = { scheme: "file", language: languageId };
const completionTrigger = ".";
const signatureTriggers = ["(", ","];
const signatureRetriggers = [","];
const signatureParameterLabelPair = 2;
const invokedTrigger = 1;
const characterTrigger = 2;
const protocolKindBase = 1;
const typingFirstTrigger = "}";
const typingMoreTriggers = [";", "\n"];
const quickFixKind = "quickfix";
const logMessageMethod = "window/logMessage";
const devkitId = "cdelta.cdelta-devkit";
const showOutput = "Show output";
const startDebuggingCommand = "cdelta.startDebugging";
const lensCommands = ["cdelta.run", "cdelta.test"];
const debugLensCommands = ["cdelta.debug", "cdelta.debugTest"];

let server;

async function holdsProject() {
  const projects = await vscode.workspace.findFiles(projectPattern, buildOutput);
  return projects.some((project) => fs.readFileSync(project.fsPath, "utf8").includes(sdkName));
}

function isSource(document) {
  return document.uri.scheme === "file" && document.languageId === languageId;
}

function start(context) {
  const configured = vscode.workspace.getConfiguration("cdelta").get("cdcPath");
  const diagnostics = vscode.languages.createDiagnosticCollection("cdelta");
  const output = vscode.window.createOutputChannel("CΔ");
  const started = childProcess.spawn(configured || "cdc", ["lsp"], {
    cwd: vscode.workspace.workspaceFolders[0].uri.fsPath,
  });
  let running = true;
  const pending = new Map();
  let nextRequest = firstFeatureRequest;

  const send = (message) => {
    if (running) {
      started.stdin.write(frame({ jsonrpc: "2.0", ...message }));
    }
  };
  const notify = (method, params) => send({ method, params });
  const request = (method, params, refusable) =>
    new Promise((resolve, reject) => {
      if (!running) {
        resolve(null);
        return;
      }

      const id = nextRequest++;
      pending.set(id, { resolve, reject: refusable ? reject : undefined });
      send({ id, method, params });
    });
  const settleAll = () => {
    pending.forEach((entry) => entry.resolve(null));
    pending.clear();
  };
  const identified = (document) => ({ uri: document.uri.toString(), version: document.version });

  const opened = (document) => {
    if (isSource(document)) {
      notify("textDocument/didOpen", { textDocument: { ...identified(document), languageId: document.languageId, text: document.getText() } });
    }
  };

  started.stdout.on("data", reader((message) => {
    if (message.id === initializeRequest) {
      notify("initialized", {});
      vscode.workspace.textDocuments.forEach(opened);
    } else if (pending.has(message.id)) {
      const entry = pending.get(message.id);
      if (message.error && entry.reject) {
        entry.reject(new Error(message.error.message));
      } else {
        entry.resolve(message.error ? null : (message.result ?? null));
      }

      pending.delete(message.id);
    } else if (message.method === logMessageMethod) {
      output.appendLine(message.params.message);
    } else if (message.method === "textDocument/publishDiagnostics") {
      diagnostics.set(vscode.Uri.parse(message.params.uri), message.params.diagnostics.map(translated));
    }
  }));
  let errors = "";
  started.stderr.on("data", (chunk) => {
    errors += chunk.toString();
    output.append(chunk.toString());
  });
  started.on("error", (error) => {
    running = false;
    settleAll();
    vscode.window.showErrorMessage(`cdc lsp did not start: ${error.message}. Set cdelta.cdcPath.`);
  });
  started.on("exit", (code, signal) => {
    const unexpected = running;
    running = false;
    settleAll();
    output.appendLine(`cdc lsp exited with code ${code}`);
    if (unexpected) {
      vscode.window.showErrorMessage(exitMessage(code, signal, errors), showOutput).then((chosen) => {
        if (chosen === showOutput) {
          output.show();
        }
      });
    }
  });

  context.subscriptions.push(
    diagnostics,
    output,
    vscode.languages.registerCompletionItemProvider(sourceSelector, completionProvider(request), completionTrigger),
    vscode.languages.registerHoverProvider(sourceSelector, hoverProvider(request)),
    vscode.languages.registerSignatureHelpProvider(
      sourceSelector,
      signatureHelpProvider(request),
      { triggerCharacters: signatureTriggers, retriggerCharacters: signatureRetriggers },
    ),
    vscode.languages.registerDefinitionProvider(sourceSelector, definitionProvider(request, "textDocument/definition")),
    vscode.languages.registerTypeDefinitionProvider(sourceSelector, definitionProvider(request, "textDocument/typeDefinition")),
    vscode.languages.registerReferenceProvider(sourceSelector, referenceProvider(request)),
    vscode.languages.registerDocumentHighlightProvider(sourceSelector, highlightProvider(request)),
    vscode.languages.registerRenameProvider(sourceSelector, renameProvider(request)),
    vscode.languages.registerDocumentFormattingEditProvider(sourceSelector, formattingProvider(request)),
    vscode.languages.registerDocumentRangeFormattingEditProvider(sourceSelector, rangeFormattingProvider(request)),
    vscode.languages.registerOnTypeFormattingEditProvider(sourceSelector, typingProvider(request), typingFirstTrigger, ...typingMoreTriggers),
    vscode.languages.registerCodeLensProvider(sourceSelector, codeLensProvider(request)),
    ...lensCommands.map((command) => vscode.commands.registerCommand(command, (...args) => execute(request, output, command, args))),
    ...debugLensCommands.map((command) => vscode.commands.registerCommand(command, (...args) => debug(request, command, args))),
    vscode.languages.registerCodeActionsProvider(sourceSelector, codeActionProvider(request), {
      providedCodeActionKinds: [vscode.CodeActionKind.QuickFix, vscode.CodeActionKind.Refactor],
    }),
    vscode.workspace.onDidOpenTextDocument(opened),
    vscode.workspace.onDidChangeTextDocument((change) => {
      if (isSource(change.document) && change.contentChanges.length > 0) {
        notify("textDocument/didChange", { textDocument: identified(change.document), contentChanges: [{ text: change.document.getText() }] });
      }
    }),
    vscode.workspace.onDidSaveTextDocument((document) => {
      if (isSource(document)) {
        notify("textDocument/didSave", { textDocument: identified(document) });
      }
    }),
    vscode.workspace.onDidCloseTextDocument((document) => {
      if (isSource(document)) {
        notify("textDocument/didClose", { textDocument: identified(document) });
      }
    }),
  );

  send({ id: initializeRequest, method: "initialize", params: { processId: process.pid, rootUri: null, capabilities: {} } });
  return () => {
    send({ id: shutdownRequest, method: "shutdown" });
    notify("exit");
    running = false;
    started.stdin.end();
  };
}

function rangeOf(range) {
  return new vscode.Range(range.start.line, range.start.character, range.end.line, range.end.character);
}

function markdownOf(contents) {
  const text = typeof contents === "string" ? contents : contents.value;
  return new vscode.MarkdownString(text);
}

function completionProvider(request) {
  return {
    async provideCompletionItems(document, position, token, context) {
      const triggered = context.triggerKind === vscode.CompletionTriggerKind.TriggerCharacter;
      const result = await request("textDocument/completion", {
        textDocument: { uri: document.uri.toString() },
        position: { line: position.line, character: position.character },
        context: { triggerKind: triggered ? characterTrigger : invokedTrigger, triggerCharacter: context.triggerCharacter },
      });
      if (!result) {
        return undefined;
      }

      return result.items.map((entry) => {
        const item = new vscode.CompletionItem(entry.label, entry.kind ? entry.kind - protocolKindBase : undefined);
        item.filterText = entry.filterText;
        item.sortText = entry.sortText;
        item.detail = entry.detail;
        if (entry.textEdit) {
          item.range = rangeOf(entry.textEdit.range);
          item.insertText = entry.textEdit.newText;
        }

        item.entry = entry;
        return item;
      });
    },
    async resolveCompletionItem(item) {
      const resolved = await request("completionItem/resolve", item.entry);
      if (resolved && resolved.documentation) {
        item.documentation = markdownOf(resolved.documentation);
      }

      return item;
    },
  };
}

function hoverProvider(request) {
  return {
    async provideHover(document, position) {
      const result = await request("textDocument/hover", {
        textDocument: { uri: document.uri.toString() },
        position: { line: position.line, character: position.character },
      });
      if (!result) {
        return undefined;
      }

      return new vscode.Hover(markdownOf(result.contents), result.range ? rangeOf(result.range) : undefined);
    },
  };
}

function positionParams(document, position) {
  return { textDocument: { uri: document.uri.toString() }, position: { line: position.line, character: position.character } };
}

function locationOf(entry) {
  return new vscode.Location(vscode.Uri.parse(entry.uri), rangeOf(entry.range));
}

function signatureHelpProvider(request) {
  return {
    async provideSignatureHelp(document, position, token, context) {
      const result = await request("textDocument/signatureHelp", {
        ...positionParams(document, position),
        context: { triggerCharacter: context.triggerCharacter },
      });
      if (!result) {
        return undefined;
      }

      const help = new vscode.SignatureHelp();
      help.activeSignature = result.activeSignature;
      help.activeParameter = result.activeParameter;
      help.signatures = result.signatures.map((entry) => {
        const signature = new vscode.SignatureInformation(entry.label, entry.documentation && markdownOf(entry.documentation));
        signature.parameters = entry.parameters.map((parameter) => {
          const label = parameter.label.length === signatureParameterLabelPair ? parameter.label : String(parameter.label);
          return new vscode.ParameterInformation(label, parameter.documentation && markdownOf(parameter.documentation));
        });
        return signature;
      });
      return help;
    },
  };
}

function definitionProvider(request, method) {
  return {
    async provideDefinition(document, position) {
      const result = await request(method, positionParams(document, position));
      return result ? result.map(locationOf) : undefined;
    },
    async provideTypeDefinition(document, position) {
      const result = await request(method, positionParams(document, position));
      return result ? result.map(locationOf) : undefined;
    },
  };
}

function referenceProvider(request) {
  return {
    async provideReferences(document, position, context) {
      const result = await request("textDocument/references", {
        ...positionParams(document, position),
        context: { includeDeclaration: context.includeDeclaration },
      });
      return result ? result.map(locationOf) : undefined;
    },
  };
}

function highlightProvider(request) {
  return {
    async provideDocumentHighlights(document, position) {
      const result = await request("textDocument/documentHighlight", positionParams(document, position));
      return result ? result.map((entry) => new vscode.DocumentHighlight(rangeOf(entry.range), entry.kind)) : undefined;
    },
  };
}

function renameProvider(request) {
  return {
    async prepareRename(document, position) {
      const result = await request("textDocument/prepareRename", positionParams(document, position), true);
      return result ? { range: rangeOf(result.range), placeholder: result.placeholder } : undefined;
    },
    async provideRenameEdits(document, position, newName) {
      const result = await request("textDocument/rename", { ...positionParams(document, position), newName }, true);
      const edit = new vscode.WorkspaceEdit();
      for (const [uri, edits] of Object.entries(result ? result.changes : {})) {
        for (const change of edits) {
          edit.replace(vscode.Uri.parse(uri), rangeOf(change.range), change.newText);
        }
      }

      return edit;
    },
  };
}

function formattingOptions(options) {
  return { tabSize: options.tabSize, insertSpaces: options.insertSpaces };
}

function editsOf(result) {
  return result ? result.map((edit) => new vscode.TextEdit(rangeOf(edit.range), edit.newText)) : undefined;
}

function formattingProvider(request) {
  return {
    async provideDocumentFormattingEdits(document, options) {
      return editsOf(await request("textDocument/formatting", { textDocument: { uri: document.uri.toString() }, options: formattingOptions(options) }));
    },
  };
}

function rangeFormattingProvider(request) {
  return {
    async provideDocumentRangeFormattingEdits(document, range, options) {
      return editsOf(
        await request("textDocument/rangeFormatting", {
          textDocument: { uri: document.uri.toString() },
          range: { start: { line: range.start.line, character: range.start.character }, end: { line: range.end.line, character: range.end.character } },
          options: formattingOptions(options),
        }),
      );
    },
  };
}

function typingProvider(request) {
  return {
    async provideOnTypeFormattingEdits(document, position, character, options) {
      return editsOf(await request("textDocument/onTypeFormatting", { ...positionParams(document, position), ch: character, options: formattingOptions(options) }));
    },
  };
}

function protocolDiagnostic(diagnostic) {
  return {
    range: { start: { line: diagnostic.range.start.line, character: diagnostic.range.start.character }, end: { line: diagnostic.range.end.line, character: diagnostic.range.end.character } },
    message: diagnostic.message,
    code: diagnostic.code,
    source: diagnostic.source,
  };
}

function codeActionProvider(request) {
  return {
    async provideCodeActions(document, range, context) {
      const result = await request("textDocument/codeAction", {
        textDocument: { uri: document.uri.toString() },
        range: { start: { line: range.start.line, character: range.start.character }, end: { line: range.end.line, character: range.end.character } },
        context: { diagnostics: context.diagnostics.map(protocolDiagnostic), only: context.only ? [context.only.value] : undefined },
      });
      if (!result) {
        return undefined;
      }

      return result.map((entry) => {
        const kind = entry.kind === quickFixKind ? vscode.CodeActionKind.QuickFix : vscode.CodeActionKind.Refactor;
        const action = new vscode.CodeAction(entry.title, kind);
        action.entry = entry;
        return action;
      });
    },
    async resolveCodeAction(action) {
      const resolved = await request("codeAction/resolve", action.entry, true);
      const edit = new vscode.WorkspaceEdit();
      for (const [uri, edits] of Object.entries(resolved && resolved.edit ? resolved.edit.changes : {})) {
        for (const change of edits) {
          edit.replace(vscode.Uri.parse(uri), rangeOf(change.range), change.newText);
        }
      }

      action.edit = edit;
      return action;
    },
  };
}

function codeLensProvider(request) {
  return {
    async provideCodeLenses(document) {
      const result = await request("textDocument/codeLens", { textDocument: { uri: document.uri.toString() } });
      return (result ?? []).map((entry) => new vscode.CodeLens(rangeOf(entry.range), {
        title: entry.command.title,
        command: entry.command.command,
        arguments: entry.command.arguments,
      }));
    },
  };
}

async function execute(request, output, command, args) {
  output.show(true);
  const result = await request("workspace/executeCommand", { command, arguments: args }, true);
  if (result && typeof result.exitCode === "number") {
    output.appendLine(`${command} exited with code ${result.exitCode}`);
  }
}

async function debug(request, command, args) {
  if (!vscode.extensions.getExtension(devkitId)) {
    vscode.window.showErrorMessage(`Debugging needs the CΔ Devkit extension (${devkitId}).`);
    return;
  }

  const result = await request("workspace/executeCommand", { command, arguments: args }, true);
  if (result && result.debug) {
    await vscode.commands.executeCommand(startDebuggingCommand, result.debug);
  }
}

function translated(item) {
  const range = new vscode.Range(item.range.start.line, item.range.start.character, item.range.end.line, item.range.end.character);
  const diagnostic = new vscode.Diagnostic(range, item.message, item.severity - protocolSeverityBase);
  diagnostic.code = item.code;
  diagnostic.source = item.source;
  return diagnostic;
}

async function activate(context) {
  if (await holdsProject()) {
    server = start(context);
  }
}

function deactivate() {
  if (server) {
    server();
  }
}

module.exports = { activate, deactivate };
