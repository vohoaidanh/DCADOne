> **Spec area of [docs/ui](../../README.md)** · Workspace: Schematic · Plan step: **U3.7** ([PLAN.md](../../PLAN.md)) · Item status is tracked in [PLAN.md](../../PLAN.md); old IDs (LY-, WS-, PN-, CMD-) are mapped in [README.md §5](../../README.md#5-id-scheme-and-old-ids).

# 02 — Project: lifecycle, project properties, project settings

Current state (M5): New/Open/Save/Save As/Recent, the unsaved-changes prompt, autosave and recovery
work. A new project starts empty: no page, no locations, default meta (name, author, created).

---

### PR-01 New project wizard
**Behaviour.** File ▸ New project… opens a small wizard instead of the bare folder picker:
1. *Name and folder:* project name (default from the folder name), parent folder, and a preview of the
   resulting folder `…/Name.dcad`.
2. *Template:* *Empty* or *Automotive basic*. The latter adds 1 schematic page on A3 landscape, standard
   locations (engine bay, dash, cabin, front L/R, rear, battery box), a standard colour table and
   wire-number scheme.
3. *Title block data:* company, author, customer, vehicle/project number (PR-02 fields).

Finish creates the folder, saves and opens the first page.
*Built early, on the owner's report that a project could not be created (2026-11-03):* step 1 as a one-page dialog,
`NewProjectDialog` (New project, Welcome page, Ctrl+N). Steps 2 and 3 and opening the first page stay with U3.7.
**Ref.** E (project wizard), Q (new project settings). **Layer.** App. **Core.** none; it only runs existing
commands. The PR-02 fields need its ADR.
**Tests.** View-model test: the wizard result produces the expected document (pages, locations).
**Check.** Create a project from the template: page 1 is open, Location drop-downs are filled.

### PR-02 Project properties dialog
**Behaviour.** File ▸ Project properties… has these tabs:
- *General:* name, description, project number, customer, company, vehicle/plant, author, approved by,
  created (read-only), last saved (read-only).
- *Custom variables:* free name/value table, usable in title blocks as `{Project.Custom.<name>}`
  (Q "custom properties").
- *Revisions:* list of revisions (index, date, description, author). The latest revision fills the title
  block revision fields. The list is the revision history, written by hand (CR-52): add a row (next index, today, the author), edit and
  remove any row; `REVISIONS`, or a double click on the history in the title block, opens it. Who wants the checks makes the row with
  Output ▸ *Release revision* (`RELEASE`): it shows the design rule check first, errors have to be accepted, and it locks every wire
  number. The status bar names the newest revision, and says *Changed since B* once the project differs from what was released.
- *Statistics:* counts of pages, devices, wires, unconnected pins (read-only).

Every change is one undoable command.
**Ref.** Q (project properties), E (project properties). **Layer.** App. **Core.** ADR (ProjectMeta fields).
Revisions already exist (`AddRevision`).
**Tests.** Commands and view model. **Check.** Fill the customer; the title block shows it (after TB-06).

### PR-03 Project settings dialog (per project)
**Behaviour.** File ▸ Project properties ▸ *Settings* tab with defaults used by new items in this project:
- default plot frame and paper;
- default grid for new pages;
- wire defaults (CSA, colour, number scheme) — today in `ProjectSettings`/`WireNumbering`;
- cross-reference format (XR-01);
- tag display (`K1` / `-K1`);
- text sizes for tags, pin numbers and wire numbers.

**Layer.** App. **Core.** Ext (`Sheet`-independent keys in a project-level Ext if available; otherwise
part of the PR-02 ADR). **Check.** Change the default template, create a page: it uses the new template.

### PR-04 Location manager
**Behaviour.** Project ▸ Locations… is a grid of code, name, harness, with add/rename/delete. A location
in use cannot be deleted; the message lists its devices. Commands `AddLocation`/`RenameLocation`/
`RemoveLocation` already exist.
**Layer.** App. **Core.** none. **Tests.** View model. **Check.** Add `roof`; it appears in the device
Location drop-down.

### PR-05 Colour table editor
**Behaviour.** Project ▸ Wire colours… is a grid of code, name, RGB swatch, with presets (DIN 72551,
ISO 6722); commands `SetColor`/`RemoveColor`/`ApplyColorPreset` exist. The swatch colour is used when
"Show wire colours" is on (WR-17).
**Layer.** App. **Core.** none. **Check.** Add a colour, assign it to a wire, show wire colours.

### PR-06 Close project
**Behaviour.** File ▸ Close project (Ctrl+W) closes all page tabs and returns to the Welcome page, after
the unsaved-changes prompt.
**Layer.** App. **Core.** none. **Check.** Close with unsaved changes: the prompt appears.

### PR-07 Project health on open
**Behaviour.** When a project opens with load warnings (ignored files, an interrupted save, extension
data of a missing plugin), the Messages panel lists them with actions (Restore backup…).
**Layer.** App. **Core.** none (the load issues already exist). **Check.** Open a project with an
unknown file in it: a warning is listed.

### PR-08 Save feedback
**Behaviour.** The status bar shows "Saving…" and then "Saved 10:42"; a failed save shows an error banner
with Retry.
**Layer.** App. **Core.** none. **Check.** Make the folder read-only, save: the banner appears.
