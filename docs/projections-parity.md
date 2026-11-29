# Parity with native bindings

What a C# programmer reaches through bindings of native libraries, and the libraries of other areas
that a C library already serves, and where CΔ answers it. The answers are projections of the
projection monorepo (D164, D190): each package is a `SourceReference` recipe or a system library, an
annotation manifest and the CΔ projection generated from them, named `CDelta.Native.<library>`, and
it depends only on the std. Anyone corrects a fact by a pull request, and the repository builds
every package for the tier 1 targets and publishes it to NuGet. The same projections fill the gaps
of [bcl-parity.md](bcl-parity.md) and [packages-parity.md](packages-parity.md) partially until the
std or an official package answers them.

The answer is **projection**, with its library, or **open**.

## Graphics and media

| C# | CΔ | Answer | Basis or candidates |
|---|---|---|---|
| ImageSharp, SkiaSharp | `CDelta.Native.StbImage`, `CDelta.Native.Png`, `CDelta.Native.JpegTurbo`, `CDelta.Native.Skia` | projection | stb_image, libpng, libjpeg-turbo, Skia through `libSkiaSharp` |
| fonts and text shaping | `CDelta.Native.FreeType`, `CDelta.Native.HarfBuzz` | projection | FreeType, HarfBuzz |
| audio | `CDelta.Native.Miniaudio` | projection | miniaudio, which takes an allocator per context |
| physics, game frameworks | `CDelta.Native.Box2D`, `CDelta.Native.Jolt`, `CDelta.Native.Sdl` | projection | Box2D, Jolt through JoltC, SDL3 |

## UI

| C# | CΔ | Answer | Basis or candidates |
|---|---|---|---|
| Avalonia, GTK# | `CDelta.Native.Gtk` | projection | GTK4 and libadwaita ([roadmap.md](roadmap.md#later)) |
| mobile UI | | open | Qt with QML, SDL3; needs the Android and iOS targets |

## Formats

| C# | CΔ | Answer | Basis or candidates |
|---|---|---|---|
| protobuf, MessagePack, FlatBuffers | `CDelta.Native.Nanopb`, `CDelta.Native.Mpack`, `CDelta.Native.Flatcc` | projection | nanopb, mpack, flatcc |
| TOML, YAML | `CDelta.Native.Toml`, `CDelta.Native.Yaml` | projection | tomlc99, libyaml |

## Services

| C# | CΔ | Answer | Basis or candidates |
|---|---|---|---|
| Kafka, RabbitMQ, NATS, Redis clients | `CDelta.Native.Kafka`, `CDelta.Native.RabbitMq`, `CDelta.Native.Nats`, `CDelta.Native.Hiredis` | projection | librdkafka, rabbitmq-c, nats.c, hiredis |
| AWS SDK | `CDelta.Native.Aws` | projection | aws-c-*, whose allocator is per context |
