# Parity with the .NET CLI

A C# developer knows `dotnet`; `cdc` answers the same commands, so the habit carries over (D325).
`cdc` already ships a self-contained .NET, so a command with nothing of CΔ in it wraps `dotnet`
instead of being written again: `cdc` runs `dotnet` with the same arguments and the CΔ project's
properties, and prints what it prints. A command whose work differs in CΔ is `cdc`'s own. A command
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
| `dotnet restore` | `cdc restore` | own + wraps | `dotnet restore`, then `cdc fetch` for the sources of C |
| `dotnet format` | `cdc fmt`, `cdc format` | own | whitespace and style through `cdelta-editor`; analyzers' fixes are the code actions of the editor |
| `dotnet add package`, `add reference` | `cdc add` | own + wraps | `dotnet add package` for a NuGet package; C libraries and sources are `cdc`'s own |
| `dotnet remove package`, `remove reference` | `cdc remove` | own + wraps | |
| `dotnet list package` | `cdc deps` | own | the [resolved graph](driver-toolchain-sdk.md#the-dependency-graph) with linkage |
| `dotnet list package --outdated`, `--vulnerable`, `--deprecated` | `cdc deps --outdated` and the rest | wraps | NuGet decides them |
| `dotnet list reference` | `cdc deps` | own | |
| `dotnet sln` | `cdc sln` | wraps | |
| `dotnet nuget push`, `delete`, `locals`, `sources` | `cdc nuget <same>` | wraps | |
| `dotnet tool` | `cdc tool` | wraps | |
| `dotnet watch` | `cdc watch` | missing | rebuild and rerun on change; with the Performance arc (D318) |
| `dotnet msbuild` | `cdc msbuild` | wraps | |
| `dotnet --version`, `--info` | `cdc version`, `cdc --info` | own + wraps | `--info` adds the output of `dotnet --info` |
| `dotnet sdk check` | `cdc sdk check` | wraps | |
| `dotnet help`, `<command> --help` | `cdc help`, `cdc <command> --help` | own | |
| `dotnet workload` | | refused | CΔ installs toolchains with `cdc toolchain install` |
| `dotnet dev-certs`, `user-secrets` | | refused | belong to ASP.NET applications |
| `dotnet store`, `build-server` | | refused | no runtime store and no build server in CΔ |

## Only in `cdc`

`cdc lsp`, `cdc dap`, `cdc toolchain`, `cdc targets`, `cdc cimport`, `cdc refasm`, `cdc fetch`,
`cdc recipe`, `cdc generate`, `cdc project`, `cdc ir`, `cdc symbolize`, `cdc fix`, `cdc cache` and
`cdc cmake` have no `dotnet` command; [driver-toolchain-sdk.md](driver-toolchain-sdk.md)
describes them.

## Keeping it true

A test reads the table above and checks every `cdc` command of a row against the command line: a
wrapped command reaches `dotnet` with its arguments and returns its exit code, an own command is
`cdc`'s, a refused one exits with `CD0016` and its reason, and a missing one is an unknown command.
A row marked missing is a finding of its milestone.
