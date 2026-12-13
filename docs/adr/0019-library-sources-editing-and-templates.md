# ADR 0019 — Library sources, in-app editing and template parts

- Status: Accepted (2026-11-10, with [CR-08](../ui/decisions.md#4-change-requests); the owner left the choices to the
  agent: "làm theo hướng bạn cho là tốt nhất")
- Superseded in part (2026-12-13) by [ADR 0023](0023-functions-parts-and-devices-the-eplan-way.md): §Templates (template and derived
  parts) - a symbol drawn first makes a device with no part. Library sources and in-app editing stay.

## Context
A user can draw only with what the bundled library (`library/`, 23 parts, 45 symbols) holds. There is no way to add a
library folder, to make or change a part or a symbol without editing JSON by hand, or to see where a part comes from.
Step S2 ([CR-07](../ui/decisions.md#4-change-requests)) added symbol-first placing, but it builds its parts in code
(`GenericPartFactory`): the category is guessed from the symbol's file name, the part has no internal links (a fuse made
this way does not join its two nets and has no rating on its pins), its id is written into the bundled library's
`generic/` namespace, and a relay coil placed this way can never get a contact. ADR 0010 (own library first), ADR 0011
(SQLite index), ADR 0012 (embed used parts) and ADR 0018 (library symbols) stay as they are; this ADR adds what they
left open.

## Decision
- **Sources.** The catalog is built from an ordered list of library folders: the user's sources
  (`AppSettings.LibrarySources`, first wins), then the bundled library, then the built-in parts in code. The project's
  own `parts/` and `symbols/` still resolve before every source (ADR 0012). The first start creates one writable
  source, *My library* (`<Documents>/dcad/Library`, id `user.local`). A source is read-only when the user marks it so
  or when its folder cannot be written; the bundled library is always read-only.
- **One live catalog.** The shell owns a library service (`Dcad.Sdk.Library.ILibraryService`, reached through
  `IUiHost.Library`). Its `Catalog` is one `IPartCatalog` object for the life of the app whose content is swapped as a
  whole after a reload, so a `CommandContext` never holds a stale catalog. Sources are watched for file changes and
  can be reloaded by hand. A broken file is skipped and reported, never fatal (as today).
- **Search needs no database yet.** The catalog is filtered in memory; the budget is 10 000 parts filtered in under
  50 ms. The SQLite index of ADR 0011 is added only when a measured library misses that budget.
- **Editing is on a working copy.** The part editor and the symbol editor open a copy with its own undo history. Saving
  writes either a file of a writable source (revision + 1) or, for a part or symbol that lives in the project, one
  document command (`UpdateLocalPart`, `UpdateLocalSymbol`), so it is one step of the project's undo history. A library
  file is never changed by a document command, and a project never changes because a library file changed: the project
  keeps its copy until the user runs *Update from library*.
- **Symbols carry what a list needs.** `LibrarySymbol` gets `Names` (per language), `Category`, `Keywords` and
  `Palette`. This is for listing and searching; a symbol still knows nothing about parts (ADR 0018).
- **Template parts replace generated parts.** A part may carry `Template { DefaultFor, ValueAttribute, Unit, Presets,
  PinRating }`. `DefaultFor` names the symbols for which this part is what symbol-first placing uses. A template with a
  `ValueAttribute` yields a **derived part** per value (`generic/fuse-blade` + `20` → `generic/fuse-blade_20`), a pure
  function in Core (`PartTemplates.Derive`): a copy of the template with the attribute set, the pins rated when
  `PinRating` is set, `DerivedFrom` naming the template, and no `Template`. A derived part is added to the project like
  any local part. Templates are library data, so ports, internal links, categories and tag prefixes are written by a
  library author and checked by `PartValidator`, not guessed by code. A symbol no template claims falls back to a plain
  part with one pin per symbol pin.
- **A device's tag prefix is part data.** `Part.TagPrefix` wins over the category's prefix.
- **A library module.** The Library Manager, the part editor and the symbol editor are document kinds of a new built-in
  module `Dcad.Modules.Library` (workspace `*`, so every workspace can open them), written against the Sdk like the
  Schematic module (ADR 0016).

## Consequences
+ A user can add a company folder, make a part and a symbol, and draw with them, without leaving the app.
+ Symbol-first devices are electrically correct (links, ratings) because they come from validated library data.
+ The Harness workspace gets the same library tools without new work (housings, terminals, seals are parts).
− One more project (`Dcad.Modules.Library`) and one more Sdk contract (`ILibraryService`).
− A derived part is a copy: when its template changes, the project's derived parts are updated by *Update from
  library* (re-derived), like any embedded part.
− `GenericPartFactory` and the parts it wrote into projects (`generic/<symbol>-<rating>`) are removed; projects saved
  by a development build that used S2 may need their devices re-assigned (CR-04: no compatibility code).
