# DCAD One

*Brand: **DCAD**. Product: **DCAD One** - automotive wiring design. Project files are `.dcad` folders; the code, `dcad-cli` and the settings folder keep the name `dcad`.*

Open-source (MPL-2.0), cross-platform desktop software for drawing **automotive electrical schematics**
and deriving **wiring harnesses** from them.

> **Status: early development (milestone M0 — repository bootstrap).** The app currently opens an empty
> window. See [docs/10-implementation-plan.md](docs/10-implementation-plan.md) for the roadmap.

## Idea in one paragraph

Declare and configure devices (ECUs, relays, lamps, connectors…) first, connect their pins on schematic
sheets, and let dcad derive nets, wire lists, connector tables, harness topology, lengths, BOMs and
shop-floor documents from that single model. Draw like AutoCAD, store like Zuken E3, grow toward Siemens
Capital. Project files are plain, git-friendly JSON.

Planned highlights: device-centric model · ECU I/O lists and CAN/LIN networks · harness topology and
formboards · connector charts for workers · DXF/DWG import · open component library · plugin SDK.
Full vision: [docs/01-product-vision.md](docs/01-product-vision.md).

## Getting started (developers)

The .NET SDK is installed **inside the repository** (`./.dotnet`), so no machine-wide .NET install is needed.
NuGet packages are cached in your user profile (`~/.nuget/packages`) as usual.

Prerequisites: Git (2.41+ recommended), internet access for the first setup.

Windows (PowerShell):

```powershell
./scripts/install-sdk.ps1     # downloads the .NET SDK pinned in global.json into ./.dotnet
. ./scripts/env.ps1           # activates it for THIS shell only (note the leading dot)
dotnet build dcad.slnx
dotnet test --solution dcad.slnx
dotnet run --project src/Dcad.App
```

Linux / macOS:

```bash
./scripts/install-sdk.sh
source ./scripts/env.sh
dotnet build dcad.slnx
dotnet test --solution dcad.slnx
dotnet run --project src/Dcad.App
```

Tests run on Microsoft.Testing.Platform (configured in `global.json`), hence `--solution` / `--project`.

## Repository layout

| Path | Content |
|---|---|
| `src/` | Core, Engine, Sdk, IO, Canvas, Canvas.Avalonia, App, Cli |
| `plugins/` | Built-in plugins (DRC, Excel, PDF, DXF) |
| `tests/` | Architecture tests, UI smoke tests (more per milestone) |
| `docs/` | Design documents and ADRs — **start at [docs/README.md](docs/README.md)** |
| `scripts/` | Local SDK installation and shell activation |

## Contributing

Read [CONTRIBUTING.md](CONTRIBUTING.md) and the [Code of Conduct](CODE_OF_CONDUCT.md).
AI coding agents: read [CLAUDE.md](CLAUDE.md) and [docs/11-agent-guide.md](docs/11-agent-guide.md).

## License

Source code: [MPL-2.0](LICENSE). Component library data (separate repository, later): CC-BY-SA 4.0.
File format specification: CC-BY 4.0.
