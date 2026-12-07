# Parity with packages outside the BCL

What a C# programmer gets from NuGet outside the BCL, from Microsoft (`Microsoft.Extensions.*`,
`Microsoft.<area>` and the `System.*` packages shipped outside the runtime) or from the community
packages nearly every project uses, and where CΔ answers it. The answers are official packages of
the official monorepo, each named `CDelta.<area>`, whose package name is the root of its namespace
(D190). They are written in CΔ and may build on projections of
[projections-parity.md](projections-parity.md), as `CDelta.Data.Sqlite` builds on
`CDelta.Native.Sqlite`. The answers and the rule that a projection closes a gap first are those of
[bcl-parity.md](bcl-parity.md).

## Extensions

| .NET | CΔ | Answer | Basis or candidates |
|---|---|---|---|
| `Microsoft.Extensions.Logging` | | open | `CDelta.Logging`, levels decided at comptime so calls below them leave the binary |
| `Microsoft.Extensions.Configuration` | | open | `CDelta.Configuration`, over `Std.Json`, the environment and the arguments |
| `Microsoft.Extensions.DependencyInjection` | | open | `CDelta.Composition`: a container resolved when compiling, whose compilation hook writes the code that builds the graph, as explicit passing would by hand; a missing dependency is a compile error, nothing is looked up at run time, and the composition is a root no type reaches into (D282, [composition.md](composition.md)) |
| metrics and tracing exporters (OpenTelemetry) | | open | `CDelta.Diagnostics` |

## Command line

| .NET | CΔ | Answer | Basis or candidates |
|---|---|---|---|
| `System.CommandLine` | | open | `CDelta.CommandLine`, options from a struct through `TypeInfo`, help built at comptime |

## Web

| .NET | CΔ | Answer | Basis or candidates |
|---|---|---|---|
| ASP.NET Core minimal APIs | `CDelta.Web` | package | over `CDelta.Native.Facil`, the projection of facil.io ([roadmap.md](roadmap.md#later)) |
| Razor, Scriban and other templates | | open | `CDelta.Templates`: the template read with `Embed` and compiled by a compilation hook |

## Data

`System.Data` is part of the BCL, but its answer is a package (D173).

| .NET | CΔ | Answer | Basis or candidates |
|---|---|---|---|
| ADO.NET, Dapper, migrations | `CDelta.Data` | package | [roadmap.md](roadmap.md#later) |
| `Microsoft.Data.Sqlite`, Npgsql, ODBC | `CDelta.Data.Sqlite`, `CDelta.Data.Postgres`, `CDelta.Data.Odbc` | package | over `CDelta.Native.Sqlite`, `CDelta.Native.Libpq` and `CDelta.Native.Odbc` |
| CSV | | open | `CDelta.Csv`, in CΔ |

## UI

| .NET | CΔ | Answer | Basis or candidates |
|---|---|---|---|
| MAUI | `CDelta.Native.Gtk` on desktop | projection | GTK4 and libadwaita; mobile needs the Android and iOS targets |

## Testing

| .NET | CΔ | Answer | Basis or candidates |
|---|---|---|---|
| NSubstitute, Moq | `CDelta.Testing.Substitutes` | package | [substitutes.md](substitutes.md) |

## Build

| .NET | CΔ | Answer | Basis or candidates |
|---|---|---|---|
| NuGet | NuGet, C libraries by source reference, and the two monorepos (D164, D185, D190) | package | [roadmap.md](roadmap.md#later) |
| vcpkg and CMake integration | `CDelta.Vcpkg`, `CDelta.CMake` | package | dependency providers ([language/modules-build.md](language/modules-build.md#dependency-providers)) |
