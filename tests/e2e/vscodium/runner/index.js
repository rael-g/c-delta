"use strict";

const assert = require("assert");
const fs = require("fs");
const path = require("path");
const vscode = require("vscode");
const devkit = require("./devkit");

const settleTimeoutMilliseconds = 120000;
const pollIntervalMilliseconds = 100;
const hoverSummaryAllocator = "allocation failure is an error value";
const hoverSummaryConsole = "Writes a newline to standard output";
const renameRefusal = "outside this package";
const usesOfTwice = 3;
const cdDiagnosticPrefix = "CD";
const callTrigger = "(";
const memberTrigger = ".";
const formatTabSize = 4;
const resolvedActionCount = 100;
const addUsingTitle = "using Std;";
const refusedActionTitle = "Generate class 'Console'";
const messyFormatSource = "static class Fmt\n{\nstatic int Add(int a,int b)\n{\nreturn a+b;\n}\n}\n";
const formattedSource = "static class Fmt\n{\n  static int Add(int a, int b)\n  {\n    return a + b;\n  }\n}\n";
const editorConfigSource = "root = true\n[*.csz]\nindent_size = 2\n";
const missingUsingSource = "static class Fix { static void Main() { Console.WriteLine(); } }";

const probeHead = "using Std; static class Probe { static int Twice(int value) => value; static void Main() { ";
const probeTail = " } }";

function report(line) {
  fs.appendFileSync(process.env.CDELTA_E2E_REPORT, `${line}\n`);
}

async function eventually(description, attempt) {
  const deadline = Date.now() + settleTimeoutMilliseconds;
  let last;
  for (;;) {
    try {
      const value = await attempt();
      if (value) {
        return value;
      }
    } catch (error) {
      last = error;
    }

    if (Date.now() > deadline) {
      throw new Error(`timed out: ${description}${last ? `: ${last.message}` : ""}`);
    }

    await new Promise((resolve) => setTimeout(resolve, pollIntervalMilliseconds));
  }
}

async function check(name, body) {
  try {
    await body();
    report(`ok   ${name}`);
  } catch (error) {
    report(`FAIL ${name}: ${error.message}`);
    throw error;
  }
}

async function replaceAll(document, text) {
  const edit = new vscode.WorkspaceEdit();
  edit.replace(document.uri, new vscode.Range(0, 0, document.lineCount, 0), text);
  assert.ok(await vscode.workspace.applyEdit(edit));
}

async function open(file, text) {
  fs.writeFileSync(file, text);
  const document = await vscode.workspace.openTextDocument(vscode.Uri.file(file));
  await vscode.window.showTextDocument(document);
  return document;
}

function after(document, marker, occurrence = 0) {
  const text = document.getText();
  let offset = -1;
  for (let seen = 0; seen <= occurrence; seen++) {
    offset = text.indexOf(marker, offset + 1);
    assert.ok(offset >= 0, `no ${marker} in the document`);
  }

  return document.positionAt(offset + marker.length);
}

function textOf(contents) {
  return contents.map((entry) => (typeof entry === "string" ? entry : entry.value)).join("\n");
}

async function hoverText(document, position) {
  const hovers = await vscode.commands.executeCommand("vscode.executeHoverProvider", document.uri, position);
  return textOf(hovers.flatMap((hover) => hover.contents));
}

async function labels(document, position, trigger) {
  const list = await vscode.commands.executeCommand("vscode.executeCompletionItemProvider", document.uri, position, trigger);
  return list.items.map((item) => (typeof item.label === "string" ? item.label : item.label.label));
}

async function settledLabels(description, document, position, trigger, wanted) {
  return eventually(description, async () => {
    const found = await labels(document, position, trigger);
    return found.includes(wanted) ? found : undefined;
  });
}

function diagnosticsOf(document) {
  return vscode.languages.getDiagnostics(document.uri).filter((diagnostic) => String(diagnostic.code).startsWith(cdDiagnosticPrefix));
}

async function run() {
  const app = process.env.CDELTA_E2E_APP;
  const plain = process.env.CDELTA_E2E_PLAIN;

  const project = await open(path.join(app, "Program.csz"), "static class Program { static int Main() { object boxed = 1; return 0; } }");
  await check("a CD diagnostic appears and clears after a fix", async () => {
    await eventually("a CD diagnostic", () => diagnosticsOf(project).length > 0);
    await replaceAll(project, "static class Program { static int Main() => 0; }");
    await eventually("the diagnostic to clear", () => diagnosticsOf(project).length === 0);
  });

  await check("a .csz document is of the language cdelta", async () => {
    assert.strictEqual(project.languageId, "cdelta");
  });

  const probe = path.join(plain, "Probe.csz");
  const consoleSource = `${probeHead}Console.WriteLine();${probeTail}`;
  const loose = await open(probe, consoleSource);

  await check("completion after Console. lists WriteLine", async () => {
    await replaceAll(loose, `${probeHead}Console.${probeTail}`);
    const found = await settledLabels("WriteLine completion", loose, after(loose, "Console."), memberTrigger, "WriteLine");
    assert.ok(found.includes("WriteLine"));
  });

  await check("completion offers no .NET-only type", async () => {
    await replaceAll(loose, `${probeHead}Enumer${probeTail}`);
    await eventually("completion to answer", async () => (await vscode.commands.executeCommand("vscode.executeCompletionItemProvider", loose.uri, after(loose, "Enumer"))).items.length > 0);
    assert.ok(!(await labels(loose, after(loose, "Enumer"))).includes("Enumerable"));
    await replaceAll(loose, `${probeHead}System.${probeTail}`);
    const found = await settledLabels("System members", loose, after(loose, "System."), memberTrigger, "Math");
    assert.ok(!found.includes("Console"));
  });

  await check("hover on WriteLine shows its summary", async () => {
    await replaceAll(loose, consoleSource);
    const text = await eventually("hover on WriteLine", async () => {
      const shown = await hoverText(loose, after(loose, "Console.Write"));
      return shown.includes(hoverSummaryConsole) ? shown : undefined;
    });
    assert.ok(text.includes("Console.WriteLine()"), text);
  });

  await check("hover on IAllocator shows its summary", async () => {
    await replaceAll(loose, "static class Probe { static void M(CDelta.IAllocator allocator) { } }");
    await eventually("hover on IAllocator", async () => (await hoverText(loose, after(loose, "CDelta.IAlloc"))).includes(hoverSummaryAllocator));
  });

  await check("signature help in Console.WriteLine(", async () => {
    await replaceAll(loose, `${probeHead}Console.WriteLine(${probeTail}`);
    const help = await eventually("signature help", () =>
      vscode.commands.executeCommand("vscode.executeSignatureHelpProvider", loose.uri, after(loose, "WriteLine("), callTrigger)
        .then((result) => (result && result.signatures.length > 0 ? result : undefined)));
    const signatureLabels = help.signatures.map((signature) => signature.label);
    assert.ok(signatureLabels.includes("void Console.WriteLine()"), signatureLabels.join("\n"));
    assert.ok(signatureLabels.includes("void Console.WriteLine(ReadOnlySpan<byte> value)"), signatureLabels.join("\n"));
  });

  const listSource = `${probeHead}var list = new List<int>(); list.Add(1); Twice(1); Twice(2); int top = Math.Max(1, 2);${probeTail}`;
  await replaceAll(loose, listSource);

  await check("definition of List<int>.Add lands in the std", async () => {
    const found = await eventually("definition of Add", async () => {
      const locations = await vscode.commands.executeCommand("vscode.executeDefinitionProvider", loose.uri, after(loose, "list.Ad"));
      return locations && locations.length > 0 ? locations : undefined;
    });
    const target = found[0].uri ?? found[0].targetUri;
    assert.ok(target.fsPath.endsWith(path.join("lib", "std", "Collections", "List.csz")), target.fsPath);
  });

  await check("definition of a user method is in the file", async () => {
    const found = await vscode.commands.executeCommand("vscode.executeDefinitionProvider", loose.uri, after(loose, "Twice", 1));
    assert.strictEqual((found[0].uri ?? found[0].targetUri).fsPath, probe);
  });

  await check("references of a user method", async () => {
    const found = await vscode.commands.executeCommand("vscode.executeReferenceProvider", loose.uri, after(loose, "Twice", 1));
    assert.strictEqual(found.length, usesOfTwice);
    assert.ok(found.every((location) => location.uri.fsPath === probe));
  });

  await check("document highlights of a user method", async () => {
    const found = await vscode.commands.executeCommand("vscode.executeDocumentHighlights", loose.uri, after(loose, "Twice", 1));
    assert.strictEqual(found.length, usesOfTwice);
  });

  await check("rename of a user method edits every place", async () => {
    const edit = await vscode.commands.executeCommand("vscode.executeDocumentRenameProvider", loose.uri, after(loose, "Twic", 1), "Double");
    const edits = edit.get(loose.uri);
    assert.strictEqual(edits.length, usesOfTwice);
    const renamed = [...edits]
      .sort((left, right) => right.range.start.compareTo(left.range.start))
      .reduce((text, change) => text.slice(0, loose.offsetAt(change.range.start)) + change.newText + text.slice(loose.offsetAt(change.range.end)), loose.getText());
    assert.strictEqual(renamed, listSource.replace(/Twice/g, "Double"));
  });

  await check("rename of a std member is rejected with the server's message", async () => {
    let message = "";
    try {
      await vscode.commands.executeCommand("vscode.executeDocumentRenameProvider", loose.uri, after(loose, "list.Ad"), "Append");
    } catch (error) {
      message = String(error && error.message);
    }

    assert.ok(message.includes(renameRefusal), `message was: ${message}`);
  });

  await check("format document gives the text of the editorconfig", async () => {
    fs.writeFileSync(path.join(plain, ".editorconfig"), editorConfigSource);
    const messy = await open(path.join(plain, "Fmt.csz"), messyFormatSource);
    const edits = await eventually("formatting edits", async () => {
      const found = await vscode.commands.executeCommand("vscode.executeFormatDocumentProvider", messy.uri, { tabSize: formatTabSize, insertSpaces: true });
      return found && found.length > 0 ? found : undefined;
    });
    const edit = new vscode.WorkspaceEdit();
    edit.set(messy.uri, edits);
    assert.ok(await vscode.workspace.applyEdit(edit));
    assert.strictEqual(messy.getText(), formattedSource);
  });

  await check("the actions on a missing using hold its fix and not the refused one, and the fix clears the diagnostic", async () => {
    const fixable = await open(path.join(plain, "Fix.csz"), missingUsingSource);
    await eventually("the missing name diagnostic", () => vscode.languages.getDiagnostics(fixable.uri).length > 0);
    const range = new vscode.Range(after(fixable, "Console").translate(0, -1), after(fixable, "Console"));
    const actions = await eventually("code actions", async () => {
      const found = await vscode.commands.executeCommand("vscode.executeCodeActionProvider", fixable.uri, range, undefined, resolvedActionCount);
      return found && found.some((action) => action.title === addUsingTitle) ? found : undefined;
    });
    const titles = actions.map((action) => action.title);
    assert.ok(!titles.includes(refusedActionTitle), titles.join("\n"));
    const fix = actions.find((action) => action.title === addUsingTitle);
    assert.ok(fix.edit, "the fix was not resolved");
    assert.ok(await vscode.workspace.applyEdit(fix.edit));
    assert.ok(fixable.getText().includes(addUsingTitle), fixable.getText());
    await eventually("the diagnostic to clear", () => vscode.languages.getDiagnostics(fixable.uri).length === 0);
  });

  await devkit.run({ checks: process.env.CDELTA_E2E_CHECKS, check, open });

  await check("a .cs document is not of the language cdelta and the extension does not serve it", async () => {
    const foreign = await open(path.join(plain, "Foreign.cs"), missingUsingSource);
    const served = await open(path.join(plain, "Served.csz"), missingUsingSource);
    assert.notStrictEqual(foreign.languageId, "cdelta");
    await eventually("the diagnostics of the .csz document", () => vscode.languages.getDiagnostics(served.uri).length > 0);
    assert.strictEqual(vscode.languages.getDiagnostics(foreign.uri).length, 0);
    assert.ok(!(await hoverText(foreign, after(foreign, "Console.Write"))).includes(hoverSummaryConsole));
  });
}

module.exports = { run };
