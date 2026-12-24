"use strict";

function firstLine(text) {
  return text.split(/\r?\n/).map((line) => line.trim()).find((line) => line.length > 0);
}

function exitMessage(code, signal, errors) {
  const reason = code === null ? `signal ${signal}` : `exit code ${code}`;
  const line = firstLine(errors);
  return line ? `cdc lsp stopped (${reason}): ${line}` : `cdc lsp stopped (${reason}).`;
}

module.exports = { exitMessage };
