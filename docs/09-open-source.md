# 09 — Open Source Setup

## 1. Licensing (ADR 0003)

| Asset | License |
|---|---|
| Source code | **MPL-2.0** — header in every source file |
| Component library data (`dcad-library` repo, later) | CC-BY-SA 4.0 |
| File format specification | CC-BY 4.0 |
| Contributions | **DCO** (`git commit -s`), no CLA |

Source file header (configure via `.editorconfig` `file_header_template`):
```
// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.
```

## 2. Repository layout

```
dcad/
├─ src/
│  ├─ Dcad.Core/
│  ├─ Dcad.Engine/
│  ├─ Dcad.Sdk/
│  ├─ Dcad.IO.Project/
│  ├─ Dcad.Canvas/
│  ├─ Dcad.Canvas.Avalonia/
│  ├─ Dcad.App/
│  └─ Dcad.Cli/
├─ plugins/
│  ├─ Dcad.Plugins.DrcBasic/
│  ├─ Dcad.Plugins.Excel/
│  ├─ Dcad.Plugins.Pdf/
│  └─ Dcad.Plugins.Dxf/
├─ tests/                     # one test project per src/plugin project + Dcad.Architecture.Tests
├─ library/                   # bundled base library (built-ins + a few sample parts)
├─ schemas/v1/                # JSON schemas
├─ samples/                   # demo projects (headlamp circuit, small bus harness)
├─ docs/
├─ .github/ (workflows, ISSUE_TEMPLATE, PULL_REQUEST_TEMPLATE.md, CODEOWNERS)
├─ Directory.Build.props      # net10.0, nullable, warnings as errors, analyzers
├─ Directory.Packages.props   # central package versions
├─ global.json                # pinned SDK
├─ .editorconfig  .gitattributes  .gitignore
├─ README.md  CONTRIBUTING.md  CODE_OF_CONDUCT.md  SECURITY.md  GOVERNANCE.md  CHANGELOG.md  LICENSE
└─ dcad.slnx
```

## 3. Workflow

- `main` protected; all changes via PR (including the maintainer's), squash merge.
- Conventional Commits (`feat:`, `fix:`, `docs:`, `refactor:`, `test:`, `chore:`), signed off (DCO).
- SemVer; CHANGELOG generated from commits.
- CI (GitHub Actions) on Windows, Linux, macOS: restore, build, test, `dotnet format --verify-no-changes`, coverage.
- Releases: tag → Velopack packages for 3 OS → GitHub Release.
- Translations: `.resx`; Weblate when the first translator appears.
- Labels: `good first issue`, `help wanted`, `area:core|engine|canvas|ui|io|plugin|library|docs`.

## 4. Governance

Start as BDFL (founder decides). `GOVERNANCE.md` documents how contributors become maintainers
once there are several.

## 5. Now vs later

| Now (M0) | First contributors | Community grows |
|---|---|---|
| LICENSE, headers, README, short CONTRIBUTING, CoC | Detailed CONTRIBUTING, issue templates | Full governance, more maintainers |
| Project split + architecture tests | External plugin loading | Plugin catalog repo |
| English code, `.resx` UI | Weblate | Docs website |
| `formatVersion` + schemas | `Dcad.Sdk` 1.0 stability promise | RFC process for big changes |
| CI on 3 OS | Velopack release pipeline | Scheduled releases |
