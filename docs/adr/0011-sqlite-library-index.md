# ADR 0011 — SQLite as a rebuildable library search index

- Status: Accepted (2026-10-18)

## Context
Libraries are JSON files (one per part). Searching thousands of files by MPN/description on every
keystroke is too slow. Horizon EDA and LibrePCB use the same pattern: text files as source of truth,
SQLite as cache.

## Decision
Maintain `library-index.db` (SQLite, via Microsoft.Data.Sqlite — license to verify in M0) in the user
cache directory. It indexes all configured library sources and is rebuilt incrementally from file
timestamps/hashes. Deleting it is always safe. Project data never goes into SQLite.

## Consequences
+ Fast search and filtering; files remain diffable and shareable.
− Index invalidation logic must be tested (file added/changed/removed, source removed).
