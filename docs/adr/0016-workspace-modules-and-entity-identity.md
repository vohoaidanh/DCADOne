# ADR 0016 — Workspace modules on Sdk contracts, and entity identity

- Status: Accepted (2026-10-24, owner at the U2.1 gate)

## Context
dcad grows from one Schematic UI (M5) to three workspaces: Schematic, Harness and, later, the Layout plugin
(M13). If each workspace is wired into the shell by hand, every new one needs shell changes, and plugins can
never add a workspace. Selection, cross-probing and reports also need one way to name any entity, including
plugin entities stored in `ExtFiles` (ADR 0013).

## Decision
- **Built-in modules (D-36).** Schematic and Harness are built-in modules (`Dcad.Modules.*`) written only against
  `Dcad.Sdk`, like a plugin. An architecture test forbids `Dcad.Modules.*` → `Dcad.App`.
- **Module contracts (CORE-E2, docs/ui/representations.md REP-11…REP-15)**, additive to the M5-T13 contributions
  in `Dcad.Sdk.Ui` and registered through `IPluginRegistry`:
  `IWorkspaceContribution`, `IRibbonContribution` (the ribbon as data: `RibbonTabSpec` / `RibbonGroupSpec` /
  `RibbonItemSpec`), `IDocumentKind`, `INavigationTabContribution`, `IRepresentationProvider`,
  `IEntityKindContribution`. `ICommandContribution.Scope` names the workspace a typed command belongs to (SH-25).
- **Start-up validation.** `PluginRegistry.Build` rejects duplicate ids and references to unknown workspaces,
  document kinds and navigation tabs; `RibbonValidation.Validate` (run by the host, which knows its commands and
  resources) rejects ribbon items whose command is not registered and label keys missing in en or vi.
- **Entity identity (CORE-E1).** One `EntityRef` (kind + id, `ext:<plugin>/<name>` for plugin kinds) for
  selection, DRC subjects and reports. Built in U3.3, where selection first needs it (CR-01).
- **Contracts grow only with a consumer.** A contract member is added when a module needs it; the Harness module
  (U4.1) is the second consumer that validates them. `IViewContribution` merges into `IDocumentKind` in U2.5, so
  there is one document-type contract.
- **Re-hosting in slices.** U2.5 moves the M5 Schematic features in slices (module project + workspace, document
  kinds, ribbon data, navigation tabs, commands); each slice keeps the behaviour, keeps every test green, is
  reviewed and committed on its own.

## Consequences
+ A workspace (or the Layout plugin) plugs in without shell changes; built-in modules prove the contracts.
+ Wrong ids fail loudly at start-up instead of showing an empty ribbon button.
− Built-in features must be re-hosted through the contracts (U2.5), with no behaviour change.
− Content stays `object` (an Avalonia control in the app) so the Sdk remains UI-framework neutral.
