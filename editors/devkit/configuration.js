"use strict";

const path = require("path");

const debugType = "cdelta";
const launchRequest = "launch";
const projectExtension = ".csproj";
const sourceExtension = ".csz";
const defaultName = "CΔ: debug";

function projectOf(file, fileSystem) {
  for (let directory = path.dirname(file); ; directory = path.dirname(directory)) {
    const found = fileSystem
      .list(directory)
      .filter((entry) => entry.endsWith(projectExtension))
      .sort()[0];
    if (found) {
      return path.join(directory, found);
    }

    if (path.dirname(directory) === directory) {
      return undefined;
    }
  }
}

function programOf(file, fileSystem) {
  if (!file) {
    return undefined;
  }

  return projectOf(file, fileSystem) ?? (file.endsWith(sourceExtension) ? file : undefined);
}

function resolveConfiguration(configuration, activeFile, fileSystem) {
  const resolved = { ...configuration };
  if (!resolved.type) {
    resolved.type = debugType;
  }

  if (!resolved.request) {
    resolved.request = launchRequest;
  }

  if (!resolved.name) {
    resolved.name = defaultName;
  }

  if (!resolved.program) {
    const program = programOf(activeFile, fileSystem);
    if (!program) {
      return undefined;
    }

    resolved.program = program;
  }

  return resolved;
}

function sessionConfiguration(debug) {
  const configuration = { type: debugType, request: launchRequest, name: debug.test ? `CΔ: debug ${debug.test}` : defaultName, program: debug.program };
  if (debug.test) {
    configuration.test = debug.test;
  }

  return configuration;
}

module.exports = { debugType, projectOf, programOf, resolveConfiguration, sessionConfiguration };
