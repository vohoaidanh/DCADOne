# ADR 0024 - Tables of the project stay open for add-ons

- Status: **Accepted in part** (owner, 2026-12-26: "các phần như BOM, Addon để sau thôi, mục tiêu ... là phần mềm sẽ linh hoạt, sau này dễ sửa không bị bể kiến
  trúc"). The four rules below hold from now on. The rest, *data sets*, is **deferred**: an idea to start from, not a plan.

## Context

The bill of materials, the wire list, the cut list and others may one day be managed on their own (rows added by hand, prices, orders) and be
extended by add-ons, as Odoo's models are. Nobody needs that now. What is needed now is that it can be added later without taking dcad apart.

What is there today: `ReportBuilder` makes six reports as plain rows, with no UI types; ADR 0013 keeps an add-on's data in the project when the add-on is
missing. Several extension points named in docs/15 (`IReportGenerator`, `IExtensionDataType`, `IPluginCollection`, `IPartCategory`) are not built.

## Decision - four rules, cheap to keep

1. **Rows are made in one place.** The rows of a table come from one function in Engine that knows nothing of pages, sheets or files. A page, the
   harness's sheet, a print and an export ask that function; none works out rows of its own.
2. **Showing is apart from being.** What shows a table stores the table's id, its place and its columns, nothing of its rows. Taking a table off a sheet
   changes nothing in the table.
3. **Names, not positions.** Tables, columns, things to show, settings pages and commands have an id. What is stored names the id; an unknown id is kept
   and passed over, so an older dcad, or one without the add-on, loses nothing.
4. **Lists, not switches.** What can grow is a list dcad fills itself (commands, tools, columns, prints, things to show, settings pages). Another
   entry is an addition, never a change of what is there. A list becomes public in the Sdk when an add-on asks for it (HADR-0008 §4).

The core model stays typed: no add-on changes what a wire is or how a net is found (ADR 0001, 0005).

## Deferred: data sets

When it is wanted: a table with an id becomes a *set* with fields, named steps from source to rows, saved views, and *entries* - what a user decided about a
row, stored by the row's key, the rows themselves never. An add-on extends a set where it is (a field, a step, a view, an action), or makes a new one from
it. Rules 1 to 4 are what this needs from the code written until then; entries would be a new file in the project and change none that is there.

## Consequences

- No step is added to the harness plan, and CR-49 stays as it was proposed.
- The tables of the harness (MC-44) are written by these rules.
- An architecture test holds rule 1: only Engine makes report rows.

## References

ADR 0001, 0005, 0013; docs/15-extensibility.md; HADR-0008; D-H77, D-H82, D-H83.
