"use strict";

const childProcess = require("child_process");
const fs = require("fs");
const vscode = require("vscode");
const { frame, reader } = require("./channel");

const sdkName = "CDelta.Sdk";
const projectPattern = "**/*.csproj";
const buildOutput = "**/{bin,obj,artifacts}/**";
const protocolSeverityBase = 1;
const initializeRequest = 1;
const shutdownRequest = 2;
const firstFeatureRequest = 3;
const sourceSelector = { scheme: "file", pattern: "**/*.cs" };
const completionTrigger = ".";
const invokedTrigger = 1;
const characterTrigger = 2;
const protocolKindBase = 1;

let server;

async function holdsProject() {
  const projects = await vscode.workspace.findFiles(projectPattern, buildOutput);
  return projects.some((project) => fs.readFileSync(project.fsPath, "utf8").includes(sdkName));
}

function isSource(document) {
  return document.uri.scheme === "file" && document.uri.fsPath.endsWith(".cs");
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
  const request = (method, params) =>
    new Promise((resolve) => {
      if (!running) {
        resolve(null);
        return;
      }

      const id = nextRequest++;
      pending.set(id, resolve);
      send({ id, method, params });
    });
  const settleAll = () => {
    pending.forEach((resolve) => resolve(null));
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
      pending.get(message.id)(message.error ? null : (message.result ?? null));
      pending.delete(message.id);
    } else if (message.method === "textDocument/publishDiagnostics") {
      diagnostics.set(vscode.Uri.parse(message.params.uri), message.params.diagnostics.map(translated));
    }
  }));
  started.stderr.on("data", (chunk) => output.append(chunk.toString()));
  started.on("error", (error) => {
    running = false;
    settleAll();
    vscode.window.showErrorMessage(`cdc lsp did not start: ${error.message}. Set cdelta.cdcPath.`);
  });
  started.on("exit", (code) => {
    running = false;
    settleAll();
    output.appendLine(`cdc lsp exited with code ${code}`);
  });

  context.subscriptions.push(
    diagnostics,
    output,
    vscode.languages.registerCompletionItemProvider(sourceSelector, completionProvider(request), completionTrigger),
    vscode.languages.registerHoverProvider(sourceSelector, hoverProvider(request)),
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
