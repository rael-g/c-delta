"use strict";

const childProcess = require("child_process");
const fs = require("fs");
const path = require("path");
const vscode = require("vscode");
const { debugType, projectOf, resolveConfiguration, sessionConfiguration } = require("./configuration");
const { lineReader, listing, parseLine, terminalText, toResult } = require("./results");

const sdkName = "CDelta.Sdk";
const projectPattern = "**/*.csproj";
const buildOutput = "**/{bin,obj,artifacts}/**";
const sourcePattern = "**/*.csz";
const controllerId = "cdelta";
const controllerLabel = "CΔ";
const idSeparator = "#";
const defaultCommand = "cdc";
const refreshDelayMilliseconds = 500;

const fileSystem = {
  list(directory) {
    try {
      return fs.readdirSync(directory);
    } catch {
      return [];
    }
  },
};

function cdcPath() {
  return vscode.workspace.getConfiguration("cdelta").get("cdcPath") || defaultCommand;
}

function activeFile() {
  return vscode.window.activeTextEditor?.document.uri.fsPath;
}

function folderOf(file) {
  return vscode.workspace.getWorkspaceFolder(vscode.Uri.file(file));
}

async function projects() {
  const found = await vscode.workspace.findFiles(projectPattern, buildOutput);
  return found.map((uri) => uri.fsPath).filter((file) => fs.readFileSync(file, "utf8").includes(sdkName)).sort();
}

function collect(command, args, directory) {
  return new Promise((resolve) => {
    const started = childProcess.spawn(command, args, { cwd: directory });
    let out = "";
    started.stdout.on("data", (chunk) => (out += chunk.toString()));
    started.on("error", () => resolve({ out, status: -1 }));
    started.on("close", (status) => resolve({ out, status }));
  });
}

function debugConfigurationProvider() {
  return {
    provideDebugConfigurations() {
      return [{ type: debugType, request: "launch", name: "CΔ: debug", program: "${workspaceFolder}" }];
    },
    resolveDebugConfiguration(folder, configuration) {
      const resolved = resolveConfiguration(configuration, activeFile(), fileSystem);
      if (!resolved) {
        vscode.window.showErrorMessage("CΔ: open a source file of the project to debug, or set program in launch.json.");
      }

      return resolved;
    },
  };
}

function adapterFactory() {
  return {
    createDebugAdapterDescriptor() {
      return new vscode.DebugAdapterExecutable(cdcPath(), ["dap"]);
    },
  };
}

function startDebugging(debug) {
  const folder = folderOf(debug.program) ?? vscode.workspace.workspaceFolders?.[0];
  return vscode.debug.startDebugging(folder, sessionConfiguration(debug));
}

function runProject() {
  const file = activeFile();
  const project = file && projectOf(file, fileSystem);
  if (!project) {
    vscode.window.showErrorMessage("CΔ: open a source file of the project to run.");
    return;
  }

  const terminal = vscode.window.createTerminal({
    name: `CΔ: ${path.basename(project)}`,
    shellPath: cdcPath(),
    shellArgs: ["run", project],
    cwd: path.dirname(project),
  });
  terminal.show();
}

function testId(project, name) {
  return project + idSeparator + name;
}

function createTests(context) {
  const controller = vscode.tests.createTestController(controllerId, controllerLabel);
  const outcomes = new Map();
  const projectItems = new Map();

  async function refreshProject(project) {
    const { out } = await collect(cdcPath(), ["test", project, "--list", "--json"], path.dirname(project));
    let item = projectItems.get(project);
    if (!item) {
      item = controller.createTestItem(project, path.basename(project), vscode.Uri.file(project));
      projectItems.set(project, item);
      controller.items.add(item);
    }

    const children = listing(out).map((entry) => {
      const child = controller.createTestItem(testId(project, entry.name), entry.name, vscode.Uri.file(entry.file));
      child.range = new vscode.Range(Math.max(entry.line - 1, 0), 0, Math.max(entry.line - 1, 0), 0);
      child.testName = entry.name;
      return child;
    });
    item.children.replace(children);
  }

  async function refresh() {
    const all = await projects();
    for (const project of [...projectItems.keys()].filter((project) => !all.includes(project))) {
      controller.items.delete(project);
      projectItems.delete(project);
    }

    await Promise.all(all.map(refreshProject));
  }

  function select(request) {
    const roots = request.include?.length ? [...request.include] : [...projectItems.values()];
    const excluded = new Set((request.exclude ?? []).map((item) => item.id));
    const byProject = new Map();
    for (const item of roots) {
      const project = item.parent ? item.parent.id : item.id;
      const entry = byProject.get(project) ?? { whole: false, tests: [] };
      if (item.parent) {
        entry.tests.push(item);
      } else {
        item.children.forEach((child) => !excluded.has(child.id) && entry.tests.push(child));
        entry.whole = excluded.size === 0;
      }

      byProject.set(project, entry);
    }

    return byProject;
  }

  async function runProjectTests(run, project, entry, token) {
    const wanted = new Map(entry.tests.map((item) => [item.testName, item]));
    const filters = entry.whole ? [undefined] : [...wanted.keys()];
    for (const filter of filters) {
      if (token.isCancellationRequested) {
        return;
      }

      await new Promise((resolve) => {
        const args = ["test", project, "--json", ...(filter === undefined ? [] : ["--filter", filter])];
        const started = childProcess.spawn(cdcPath(), args, { cwd: path.dirname(project) });
        token.onCancellationRequested(() => started.kill());
        const reader = lineReader((line) => {
          const event = parseLine(line);
          const result = event && toResult(event);
          const item = result?.name && wanted.get(result.name);
          if (!item) {
            return;
          }

          if (result.kind === "start") {
            run.started(item);
          } else if (result.kind === "end") {
            outcomes.set(result.name, result.outcome);
            run.appendOutput(terminalText(result.output), undefined, item);
            if (result.state === "passed") {
              run.passed(item, result.durationMs);
            } else if (result.state === "failed") {
              run.failed(item, new vscode.TestMessage(result.output), result.durationMs);
            } else {
              run.skipped(item);
            }
          }
        });
        started.stdout.on("data", (chunk) => reader.write(chunk.toString()));
        started.stderr.on("data", (chunk) => run.appendOutput(terminalText(chunk.toString())));
        started.on("error", () => resolve());
        started.on("close", () => {
          reader.end();
          resolve();
        });
      });
    }
  }

  async function execute(request, token) {
    const run = controller.createTestRun(request);
    const selected = select(request);
    for (const [project, entry] of selected) {
      if (!projectItems.has(project)) {
        continue;
      }

      await runProjectTests(run, project, entry, token);
    }

    run.end();
  }

  async function debug(request) {
    const selected = select(request);
    for (const [project, entry] of selected) {
      for (const item of entry.tests.slice(0, 1)) {
        await startDebugging({ program: project, test: item.testName });
      }
    }
  }

  controller.createRunProfile("Run", vscode.TestRunProfileKind.Run, execute, true);
  controller.createRunProfile("Debug", vscode.TestRunProfileKind.Debug, (request) => debug(request), true);
  controller.refreshHandler = refresh;

  let timer;
  const schedule = () => {
    clearTimeout(timer);
    timer = setTimeout(refresh, refreshDelayMilliseconds);
  };
  const watcher = vscode.workspace.createFileSystemWatcher(sourcePattern);
  watcher.onDidChange(schedule);
  watcher.onDidCreate(schedule);
  watcher.onDidDelete(schedule);
  context.subscriptions.push(controller, watcher, { dispose: () => clearTimeout(timer) });
  refresh();
  return { controller, outcomes, refresh, execute };
}

function activate(context) {
  const tests = createTests(context);
  context.subscriptions.push(
    vscode.debug.registerDebugConfigurationProvider(debugType, debugConfigurationProvider()),
    vscode.debug.registerDebugAdapterDescriptorFactory(debugType, adapterFactory()),
    vscode.commands.registerCommand("cdelta.startDebugging", startDebugging),
    vscode.commands.registerCommand("cdelta.runProject", runProject),
    vscode.commands.registerCommand("cdelta.refreshTests", tests.refresh),
  );
  return tests;
}

module.exports = { activate };
