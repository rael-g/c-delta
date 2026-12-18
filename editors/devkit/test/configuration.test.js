"use strict";

const assert = require("assert");
const test = require("node:test");
const { projectOf, resolveConfiguration, sessionConfiguration } = require("../configuration");

const tree = {
  "/work/app": ["app.csproj", "Program.csz"],
  "/work/app/sub": ["Util.csz"],
  "/work/loose": ["Loose.csz"],
  "/work": [],
};
const fileSystem = { list: (directory) => tree[directory] ?? [] };

test("the project of a file is the nearest project file above it", () => {
  assert.strictEqual(projectOf("/work/app/sub/Util.csz", fileSystem), "/work/app/app.csproj");
  assert.strictEqual(projectOf("/work/app/Program.csz", fileSystem), "/work/app/app.csproj");
  assert.strictEqual(projectOf("/work/loose/Loose.csz", fileSystem), undefined);
});

test("an empty configuration debugs the project of the active file", () => {
  const resolved = resolveConfiguration({}, "/work/app/sub/Util.csz", fileSystem);
  assert.deepStrictEqual(resolved, { type: "cdelta", request: "launch", name: "CΔ: debug", program: "/work/app/app.csproj" });
});

test("a source file with no project is its own program", () => {
  assert.strictEqual(resolveConfiguration({}, "/work/loose/Loose.csz", fileSystem).program, "/work/loose/Loose.csz");
});

test("a configuration keeps what it sets", () => {
  const resolved = resolveConfiguration({ type: "cdelta", request: "launch", name: "mine", program: "/x", test: "A.B", stopOnEntry: true }, "/work/app/Program.csz", fileSystem);
  assert.deepStrictEqual(resolved, { type: "cdelta", request: "launch", name: "mine", program: "/x", test: "A.B", stopOnEntry: true });
});

test("nothing is resolved when there is no program to debug", () => {
  assert.strictEqual(resolveConfiguration({}, undefined, fileSystem), undefined);
  assert.strictEqual(resolveConfiguration({}, "/work/notes.txt", fileSystem), undefined);
});

test("the debug result of a lens becomes a launch configuration", () => {
  assert.deepStrictEqual(sessionConfiguration({ program: "/p.csproj" }), { type: "cdelta", request: "launch", name: "CΔ: debug", program: "/p.csproj" });
  assert.deepStrictEqual(sessionConfiguration({ program: "/p.csproj", test: "A.B" }), { type: "cdelta", request: "launch", name: "CΔ: debug A.B", program: "/p.csproj", test: "A.B" });
});
