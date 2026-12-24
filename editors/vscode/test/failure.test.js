"use strict";

const assert = require("assert");
const test = require("node:test");
const { exitMessage } = require("../failure");

const missingRuntime = "You must install or update .NET to run this application.\n\nApp: /x/cdc\n";

test("a server that stops names its exit code and the first line it wrote to stderr", () => {
  assert.strictEqual(
    exitMessage(150, null, missingRuntime),
    "cdc lsp stopped (exit code 150): You must install or update .NET to run this application.",
  );
});

test("a server that wrote nothing names only how it stopped", () => {
  assert.strictEqual(exitMessage(1, null, ""), "cdc lsp stopped (exit code 1).");
  assert.strictEqual(exitMessage(null, "SIGSEGV", "\n  \n"), "cdc lsp stopped (signal SIGSEGV).");
});
