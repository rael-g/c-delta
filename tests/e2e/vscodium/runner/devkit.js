"use strict";

const assert = require("assert");
const fs = require("fs");
const path = require("path");
const vscode = require("vscode");

const devkitId = "cdelta.cdelta-devkit";
const passingTest = "Sample.Checks.Passes";
const failingTest = "Sample.Checks.Fails";
const stopTimeoutMilliseconds = 120000;
const pollIntervalMilliseconds = 100;
const mainMarker = "int total = 20;";
const testMarker = "int value = 4;";
const lensCommands = ["cdelta.run", "cdelta.debug", "cdelta.test", "cdelta.debugTest"];

async function eventually(description, attempt, timeout = stopTimeoutMilliseconds) {
  const deadline = Date.now() + timeout;
  for (;;) {
    const value = await attempt();
    if (value) {
      return value;
    }

    if (Date.now() > deadline) {
      throw new Error(`timed out: ${description}`);
    }

    await new Promise((resolve) => setTimeout(resolve, pollIntervalMilliseconds));
  }
}

function lineOf(file, marker) {
  const lines = fs.readFileSync(file, "utf8").split("\n");
  return lines.findIndex((line) => line.includes(marker));
}

function trackStops() {
  const stops = [];
  const frames = [];
  const registration = vscode.debug.registerDebugAdapterTrackerFactory("cdelta", {
    createDebugAdapterTracker: () => ({
      onDidSendMessage: (message) => {
        if (message.type === "event" && message.event === "stopped") {
          stops.push(message.body.reason);
        }

        if (message.type === "response" && message.command === "stackTrace" && message.body.stackFrames.length > 0) {
          frames.push(message.body.stackFrames[0].name);
        }
      },
    }),
  });
  return { stops, frames, registration };
}

async function stopAtBreakpoint(file, marker, frame, begin) {
  const uri = vscode.Uri.file(file);
  const breakpoint = new vscode.SourceBreakpoint(new vscode.Location(uri, new vscode.Position(lineOf(file, marker), 0)));
  vscode.debug.addBreakpoints([breakpoint]);
  const { stops, frames, registration } = trackStops();
  try {
    await begin();
    await eventually("the debugger to stop at the breakpoint", () => stops.includes("breakpoint"));
    await eventually(`the stop to be in ${frame}`, () => frames.some((name) => name.includes(frame)));
  } finally {
    registration.dispose();
    await Promise.resolve(vscode.debug.stopDebugging()).catch(() => undefined);
    await eventually("the session to end", () => vscode.debug.activeDebugSession === undefined);
    vscode.debug.removeBreakpoints([breakpoint]);
  }
}

async function run({ checks, check, open }) {
  const project = path.join(checks, "checks.csproj");
  const source = path.join(checks, "Checks.csz");
  const devkit = vscode.extensions.getExtension(devkitId);
  assert.ok(devkit, "the devkit is not installed");
  const api = await devkit.activate();
  await open(source, fs.readFileSync(source, "utf8"));
  const document = await vscode.workspace.openTextDocument(vscode.Uri.file(source));

  await check("the lenses over a test and the entry point offer the four commands", async () => {
    const lenses = await eventually("code lenses", async () => {
      const found = await vscode.commands.executeCommand("vscode.executeCodeLensProvider", document.uri);
      return found && found.length >= lensCommands.length ? found : undefined;
    });
    const commands = lenses.map((lens) => lens.command.command);
    lensCommands.forEach((command) => assert.ok(commands.includes(command), `${command} in ${commands.join(" ")}`));
  });

  await check("the test controller lists the tests of the project", async () => {
    const item = await eventually("the project item", () => api.controller.items.get(project));
    const names = await eventually("the tests", () => {
      const found = [];
      item.children.forEach((child) => found.push(child.label));
      return found.includes(passingTest) && found.includes(failingTest) ? found : undefined;
    });
    assert.deepStrictEqual([...names].sort(), [failingTest, passingTest]);
  });

  await check("running all tests reports a pass and a failure", async () => {
    await vscode.commands.executeCommand("testing.runAll");
    await eventually("the outcomes", () => api.outcomes.has(passingTest) && api.outcomes.has(failingTest));
    assert.strictEqual(api.outcomes.get(passingTest), "passed");
    assert.strictEqual(api.outcomes.get(failingTest), "failed");
  });

  await check("a debug session of the project of the active file stops at a breakpoint", async () => {
    await vscode.window.showTextDocument(document);
    const folder = vscode.workspace.getWorkspaceFolder(document.uri);
    await stopAtBreakpoint(source, mainMarker, "Main", async () => {
      assert.ok(await vscode.debug.startDebugging(folder, { type: "cdelta", request: "launch", name: "active file" }));
    });
  });

  await check("the debug lens of a test stops at a breakpoint inside it", async () => {
    await stopAtBreakpoint(source, testMarker, "Passes", () => vscode.commands.executeCommand("cdelta.debugTest", project, passingTest));
  });
}

module.exports = { run };
