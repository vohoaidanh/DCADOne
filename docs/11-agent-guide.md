# 11 — Guide for the Coding Agent

## 1. Before every task

1. Read the task in [10-implementation-plan.md](10-implementation-plan.md) and the documents it links.
2. Check [open-questions.md](open-questions.md); if your task depends on an open question, ask the maintainer.
3. If the design is wrong or incomplete, **stop** and propose a change (new ADR or doc edit) instead of improvising.
4. Follow [doc-conventions.md](doc-conventions.md): which document is authoritative for a topic, and never choose a
   missing value (default, unit, limit, message, key behaviour) in code — ask through open-questions.md.

## 2. Hard rules

| # | Rule |
|---|---|
| 1 | Respect the dependency table in [03-architecture.md](03-architecture.md) §2. Never reference Avalonia or Skia from Core/Engine/IO. |
| 2 | Every document mutation is an `IDocumentCommand`. UI and tools never modify the model directly. |
| 3 | The model is immutable. No mutable collections in Core public types. |
| 4 | Connectivity is never derived from geometry. Wires reference pins. |
| 5 | Derived data (nets, lengths, cross-refs, DRC) is never persisted. |
| 6 | Renderer is stateless; interaction state contains no drawing code (ADR 0006). |
| 7 | The Skia lease API is touched in exactly one class in `Dcad.Canvas.Avalonia`. |
| 8 | New NuGet package → check license against the allowlist in [08-tech-stack.md](08-tech-stack.md) and record it there. No GPL/LGPL/AGPL/commercial. |
| 9 | Never use Avalonia `TreeDataGrid` (commercial license). |
| 10 | Every source file starts with the MPL-2.0 header. |
| 11 | Code, identifiers, comments, commit messages, docs: English. User-visible strings: `.resx` (`en` + `vi`). |
| 12 | Deterministic output: sorting with explicit comparers, invariant culture, no `DateTime.Now` in Core/Engine (inject `TimeProvider`). |
| 13 | No sample data copied from proprietary libraries or vendor files. |
| 14 | Banned packages: FluentAssertions, MediatR, AutoMapper, Moq, JsonSchema.Net (OSMF fee license), Avalonia TreeDataGrid. Enforced by `Dcad.Architecture.Tests`, which also keeps a list of approved packages — add a package there only after checking its license. |
| 15 | Treat every opened file as untrusted: validate JSON against schema, guard archive paths (zip slip), limit sizes, never execute content. |
| 16 | Never delete or silently change user data: updates from libraries, migrations and renumbering report what changes and are undoable. |
| 17 | No telemetry or network calls unless the user explicitly triggers them (e.g. Library Manager download). |

## 2a. UI work

- UI tasks follow `docs/ui/PLAN.md` step by step; read `docs/ui/README.md` §2 first.
- Implement only `Ready` items of the current step; a step delivers its ribbon buttons, menus, Properties fields,
  shortcuts, en + vi strings and tests together (vertical slice).
- Never change a `Done` item or a Frozen decision without an approved change request in `docs/ui/decisions.md`.
- Catalogue tables in `docs/ui/**.md` are generated: edit `*.data.js`, then run `node docs/ui/tools/gen-md.mjs`.
- The ribbon layouts and their en / vi labels are generated from the same data:
  `node docs/ui/tools/gen-app-ribbon.mjs` (writes the Schematic module's `Ribbon/SchematicRibbonLayout.g.cs` +
  `Resources/SchematicRibbon*.resx` and the shell's `src/Dcad.App/Ribbon/ShellRibbonLayout.g.cs` +
  `Resources/Ribbon*.resx`). What an item runs is bound by hand: a Schematic item to its typed command or state in
  `src/Dcad.Modules.Schematic/Ribbon/SchematicRibbon.cs`, a shell item in `src/Dcad.App/Ribbon/RibbonBindings.cs` —
  a step that delivers a ribbon item adds its binding there. Both generators have `--check`.
- Icons (CR-27, D-112): every command icon is dcad's own, drawn in `docs/ui/tools/dcad-icons.mjs` (24 grid, layers
  painted by role - ink, paper, white, blue, green, orange, red, yellow, purple, teal - never by colour; the colours are
  `ShIcon<Role>Brush` in `Styles/ShellTheme.axaml`). Draw for an electrical CAD app, in its visual language (device =
  soft box with pins, wire = blue line between pins, page = sheet with a blue title strip, a corner badge for the
  action: green +, red ×, orange pencil, blue sync); never a consumer metaphor (a map pin for a location). A new icon:
  add it there, `node docs/ui/tools/dcad-icons.mjs` (preview `docs/ui/assets/dcad-icons.html`), then gen-app-ribbon.
  Only the shell's chrome (arrows, close, pin, search, status) keeps Material Symbols SVGs in
  `src/Dcad.App/Assets/Icons/` (CR-02; `fetch-icons.mjs`).
  Shell colours and sizes live in `src/Dcad.App/Styles/` (from `docs/ui/assets/spec.css`); never hard-code colours.
- Styling (CR-26, D-111): sizes are tokens in `Styles/ShellTokens.axaml`, colours in `ShellTheme.axaml`, looks are classes
  in `ShellStyles.axaml` (text: `error`, `notice`, `hint`, `muted`, `faint`, `small`, `caption`, `fieldLabel`,
  `colHeader`, `groupHeader`, `sectionTitle`; `Button.primary` / `small`; `Border.listFrame`; `ListBox.compact` /
  `dlgNav`; `TabControl.dlg`). Every dialog window is a `Dcad.Canvas.Avalonia.DialogFrame` (Title, Detail, Error,
  Navigation, FooterStart, Footer, Scrolls; class `flush` for a body with its own panes) drawn by the one template in
  `Styles/DialogTheme.axaml`. A view never writes a FontSize, an Opacity or a colour: `NoHardCodedStyleTests` fails it
  (the shell chrome - MainWindow, RibbonView, WelcomeView - and the Library module's StudioStyles are outside it for now).

## 3. Coding conventions

- C# latest, file-scoped namespaces, `Nullable` enabled, warnings as errors.
- Namespaces mirror folders: `Dcad.Core.Model`, `Dcad.Core.Library`, `Dcad.Core.Commands`, `Dcad.Engine.Connectivity`, …
- Records for model types; `required` + `init` properties; immutable collections (`ImmutableArray`, `ImmutableDictionary`).
- Small, focused files (one public type per file).
- Public API of `Dcad.Sdk` and `Dcad.Core` gets XML doc comments.
- No static mutable state. Use DI (`Microsoft.Extensions.DependencyInjection`) in App/Cli only.
- MVVM in App with CommunityToolkit.Mvvm; view models are testable without UI.

## 4. Testing

- Test-first for Core and Engine (red → green → refactor).
- Each command: success test + one test per violated invariant.
- Each DRC rule: positive and negative test.
- IO: round-trip and golden-file tests; golden files updated only deliberately (Verify).
- Rendering: PNG snapshot tests via headless Skia.
- Performance tests marked `[Trait("Category","Perf")]`, excluded from default CI run.
- Test naming: `Method_Scenario_Expected`.

## 5. Definition of done (per task)

- [ ] All "Done when" criteria of the task met.
- [ ] `dotnet build` with zero warnings; `dotnet test` green; `dotnet format --verify-no-changes` clean.
- [ ] Architecture tests green.
- [ ] Docs updated if behaviour/format/API changed (incl. `05-file-format.md`, schemas).
- [ ] New dependencies recorded in `08-tech-stack.md` with license.
- [ ] One Conventional Commit (or a small series) with DCO sign-off, referencing the task id (e.g. `feat(core): add wire commands [M1-T7]`).

## 6. When unsure

Prefer the simplest design that satisfies the docs. Record assumptions in the PR description
and in [open-questions.md](open-questions.md). Do not add features not in the plan.
