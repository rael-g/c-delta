# Parity with the .NET CLI

`cdc` is as capable as `dotnet` for a CΔ programmer (D378). Each `dotnet` command is decided by
its use to a CΔ programmer: when they would run it together with the `cdc` one, `cdc` wraps it,
running `dotnet` with the same arguments and the CΔ project's properties; when the wrap would be
useless but a capability of its own is useful, `cdc` has the capability without the wrap; when both,
`cdc` does its part and wraps the rest. For every other command `dotnet` stays the tool. A command
for something CΔ does not have is refused with the reason.

| Kind | Meaning |
|---|---|
| own | implemented by `cdc` |
| wraps | runs the `dotnet` command, with the arguments given |
| own + wraps | `cdc` does its part and runs the `dotnet` command for the rest |
| refused | no meaning in CΔ; `cdc` says why |
| missing | not there yet; the milestone says when |

## Commands

| `dotnet` | `cdc` | Kind | Notes |
|---|---|---|---|
| `dotnet new console`, `classlib` | `cdc new console`, `classlib`; `cdc init [--lib]` | own | the project and its `Program.csz` or `Library.csz` |
| `dotnet new xunit` and the other test templates | `cdc new test` | own | a [test project](driver-toolchain-sdk.md#test-projects) of CΔ |
| `dotnet new editorconfig`, `gitignore`, `sln`, `globaljson`, `nugetconfig`, `buildprops`, `buildtargets`, `tool-manifest` | `cdc new <same>` | wraps | the `.editorconfig` of .NET serves `.csz` as it is (D324) |
| `dotnet new <other template>` | `cdc new <same>` | refused | a template of a .NET application type produces no CΔ project |
| `dotnet build` | `cdc build` | own | `-p:name=value` and `--property:name=value` as global properties; a solution or several projects ([several projects](driver-toolchain-sdk.md#several-projects)) |
| `dotnet run` | `cdc run`, `cdc <file.csz>` | own | |
| `dotnet test` | `cdc test` | own | `dotnet test` runs `cdc test` through the SDK; a solution or several projects |
| `dotnet publish` | `cdc publish` | own | an archive per target ([publishing](driver-toolchain-sdk.md#publishing)); a solution or several projects |
| `dotnet pack` | `cdc pack` | own + wraps | `cdc refasm` writes the reference assembly, `dotnet pack` the package |
| `dotnet clean` | `cdc clean` | own + wraps | the outputs and the project caches of D319, then `dotnet clean`; a solution or several projects |
| `dotnet restore` | `cdc restore` | own + wraps | `dotnet restore`, then `cdc` downloads the sources of C |
| `dotnet format` | `cdc fmt`, `cdc format` | own | whitespace and style through `cdelta-editor`; analyzers' fixes are the code actions of the editor |
| `dotnet add package`, `add reference` | `cdc add` | own + wraps | `dotnet add package` for a NuGet package; C libraries and sources are `cdc`'s own |
| `dotnet remove package`, `remove reference` | `cdc remove` | own + wraps | |
| `dotnet list package` | `cdc deps` | own | the [resolved graph](driver-toolchain-sdk.md#the-dependency-graph) with linkage |
| `dotnet list package --outdated`, `--vulnerable`, `--deprecated` | `cdc deps --outdated` and the rest | wraps | NuGet decides them |
| `dotnet list reference` | `cdc deps` | own | |
| `dotnet sln` | `cdc sln` | wraps | |
| `dotnet nuget push`, `delete`, `locals`, `sources` | `cdc nuget <same>` | wraps | |
| `dotnet watch` | `cdc watch` | missing | rebuild and rerun on change; with the Performance arc (D318) |
| `dotnet --version`, `--info` | `cdc version`, `cdc --info` | own | |
| `dotnet help`, `<command> --help` | `cdc help`, `cdc <command> --help` | own | |
| `dotnet workload` | | refused | CΔ installs toolchains with `cdc toolchain install` |
| `dotnet dev-certs`, `user-secrets` | | refused | belong to ASP.NET applications |
| `dotnet store`, `build-server` | | refused | no runtime store and no build server in CΔ |

## Only in `cdc`

`cdc lsp`, `cdc dap`, `cdc toolchain`, `cdc targets`, `cdc cimport`, `cdc refasm`,
`cdc recipe`, `cdc generate`, `cdc project`, `cdc ir`, `cdc symbolize`, `cdc fix`, `cdc cache` and
`cdc cmake` have no `dotnet` command; [driver-toolchain-sdk.md](driver-toolchain-sdk.md)
describes them.

## Keeping it true

A test reads the table above and checks every `cdc` command of a row against the command line: a
wrapped command reaches `dotnet` with its arguments and returns its exit code, an own command is
`cdc`'s, a refused one exits with `CD0016` and its reason, and a missing one is an unknown command.
A row marked missing is a finding of its milestone.
