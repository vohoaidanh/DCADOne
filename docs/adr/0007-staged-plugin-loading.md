# ADR 0007 — Staged plugin loading

- Status: Accepted (2026-10-18)

## Decision
1. **v0.x:** plugins are referenced projects, registered at startup through `IDcadPlugin.Register`.
   Built-in features are implemented as plugins.
2. **v1.x:** load plugins from a folder at startup, one non-collectible `AssemblyLoadContext` each,
   with a `plugin.json` manifest. Enable/disable requires restart.
3. **Optional later:** collectible `AssemblyLoadContext` for hot enable/disable — only if needed,
   because unloading fails silently when the host keeps any reference to plugin types
   (static events, cached delegates, registrations). Design registries to be removable from stage 1
   so this stays possible.

## Consequences
+ Simple start; SDK API is exercised by real code from day one.
− External plugin authors wait until stage 2.
