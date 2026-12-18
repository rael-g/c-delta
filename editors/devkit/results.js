"use strict";

const startEvent = "start";
const endEvent = "end";
const summaryEvent = "summary";
const lineBreak = /\r?\n/;
const terminalBreak = "\r\n";

const outcomeStates = {
  passed: "passed",
  failed: "failed",
  skipped: "skipped",
  notRun: "skipped",
};

function parseLine(line) {
  if (!line.startsWith("{")) {
    return undefined;
  }

  try {
    return JSON.parse(line);
  } catch {
    return undefined;
  }
}

function lineReader(receive) {
  let pending = "";
  return {
    write(chunk) {
      pending += chunk;
      const lines = pending.split(lineBreak);
      pending = lines.pop();
      lines.forEach((line) => receive(line));
    },
    end() {
      if (pending) {
        receive(pending);
        pending = "";
      }
    },
  };
}

function listing(text) {
  return text
    .split(lineBreak)
    .map(parseLine)
    .filter((entry) => entry && typeof entry.name === "string")
    .map((entry) => ({ name: entry.name, file: entry.file, line: entry.line }));
}

function toResult(event) {
  if (event.event === startEvent) {
    return { kind: "start", name: event.name };
  }

  if (event.event === endEvent) {
    return {
      kind: "end",
      name: event.name,
      state: outcomeStates[event.outcome] ?? "errored",
      outcome: event.outcome,
      output: event.output ?? "",
      durationMs: event.durationMs ?? 0,
    };
  }

  if (event.event === summaryEvent) {
    return { kind: "summary", passed: event.passed, failed: event.failed, skipped: event.skipped, notRun: event.notRun };
  }

  return undefined;
}

function terminalText(output) {
  return output.replace(/\r?\n/g, terminalBreak);
}

module.exports = { parseLine, lineReader, listing, toResult, terminalText };
