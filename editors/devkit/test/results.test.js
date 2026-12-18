"use strict";

const assert = require("assert");
const test = require("node:test");
const { lineReader, listing, parseLine, terminalText, toResult } = require("../results");

test("the listing is read from the lines of cdc test --list --json", () => {
  const text = '{"name":"A.B","file":"/p/A.csz","line":3}\n{"name":"A.C","file":"/p/A.csz","line":9}\nnot json\n';
  assert.deepStrictEqual(listing(text), [
    { name: "A.B", file: "/p/A.csz", line: 3 },
    { name: "A.C", file: "/p/A.csz", line: 9 },
  ]);
});

test("an end event of a passing test keeps its output", () => {
  const result = toResult(parseLine('{"event":"end","name":"A.B","outcome":"passed","output":"hello\\n","durationMs":12}'));
  assert.deepStrictEqual(result, { kind: "end", name: "A.B", state: "passed", outcome: "passed", output: "hello\n", durationMs: 12 });
});

test("the outcomes map to the states of the test view", () => {
  const state = (outcome) => toResult({ event: "end", name: "A", outcome, output: "", durationMs: 0 }).state;
  assert.strictEqual(state("failed"), "failed");
  assert.strictEqual(state("skipped"), "skipped");
  assert.strictEqual(state("notRun"), "skipped");
});

test("start and summary events are told apart", () => {
  assert.deepStrictEqual(toResult({ event: "start", name: "A.B" }), { kind: "start", name: "A.B" });
  assert.deepStrictEqual(toResult({ event: "summary", passed: 1, failed: 2, skipped: 3, notRun: 4 }), { kind: "summary", passed: 1, failed: 2, skipped: 3, notRun: 4 });
  assert.strictEqual(toResult({ event: "other" }), undefined);
});

test("the reader joins lines split across chunks", () => {
  const lines = [];
  const reader = lineReader((line) => lines.push(line));
  reader.write('{"event":"sta');
  reader.write('rt"}\n{"event":"end"}\npartial');
  reader.end();
  assert.deepStrictEqual(lines, ['{"event":"start"}', '{"event":"end"}', "partial"]);
});

test("output is written to the terminal with carriage returns", () => {
  assert.strictEqual(terminalText("a\nb\r\nc"), "a\r\nb\r\nc");
});
