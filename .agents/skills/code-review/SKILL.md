---
name: code-review
description: Trigger an in-depth code review on demand using Alibaba Open Code Review (ocr) and project architecture rules. Use whenever the user explicitly asks to review code, PR, or current git changes.
---

# On-Demand Code Review Workflow

When the user asks to review code, follow this workflow:

## Step 1: Inspect Changes
1. Check `git status` and `git diff --stat` to see what files were modified or untracked.
2. Check if there are uncommitted changes or if a specific branch/commit is requested.

## Step 2: Run Alibaba Open Code Review (`ocr`)
Try running the installed Alibaba `ocr` tool to extract line-level insights:
```powershell
ocr review --audience agent --format json
```
- If `ocr` succeeds, parse its findings and line markers.
- If `ocr` reports no changes or requires provider auth, run `git diff` directly and inspect changed files.

## Step 3: Architecture & Invariant Verification
Cross-check against `dcad` non-negotiable rules:
- **Dependency Direction:** Core <- Engine <- Sdk / Canvas <- Canvas.Avalonia <- App.
- **Model Invariants:** Are changes immutable? Do mutations go through `IDocumentCommand`? Is derived data kept unpersisted?
- **Performance:** Check for memory allocations (Gen-0 GC, string instantiations in loops, LINQ chains on hot paths).
- **Test Integrity:** Run `dotnet test` to verify no regressions were introduced.

## Step 4: Report Findings
Present the review in a clean, actionable format:
- **Blockers (P0/P1):** Crashes, memory leaks, invariant violations, architectural breaks.
- **Improvements (P2):** Performance optimizations, missing edge-case handling.
- **Suggestions (P3):** Readability, naming, conventions.
- Include clickable links to the exact lines (`[File.cs#L10-L20](file:///path/to/File.cs#L10-L20)`).

