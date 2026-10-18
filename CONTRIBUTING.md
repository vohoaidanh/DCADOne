# Contributing to dcad

Thank you for your interest! dcad is at a very early stage; design decisions live in [docs/](docs/README.md)
(see the ADRs in `docs/adr/`). Please read the relevant documents before proposing larger changes.

## Ground rules

- **Language:** code, comments, commit messages, issues and technical docs are in **English**.
  User-visible strings go into `.resx` resources (English and Vietnamese).
- **Architecture:** follow the dependency table in [docs/03-architecture.md](docs/03-architecture.md).
  `tests/Dcad.Architecture.Tests` enforces it.
- **Licenses:** new NuGet packages must be MIT / Apache-2.0 / BSD / MPL-2.0. Check the license, add the
  package to `Directory.Packages.props` and to the approved list in the architecture tests, and record it in
  [docs/08-tech-stack.md](docs/08-tech-stack.md). No GPL/LGPL/AGPL or commercial packages.
- **Header:** every `.cs` file starts with the MPL-2.0 header (enforced by the build).
- **Tests first** for Core and Engine. The build must be warning-free and `dotnet format` clean.

## Workflow

1. Open an issue (or comment on an existing one) before large changes.
2. Branch from `main`, keep pull requests small and focused.
3. Use [Conventional Commits](https://www.conventionalcommits.org/): `feat(core): ...`, `fix(canvas): ...`.
4. **Sign off every commit** (Developer Certificate of Origin): `git commit -s`.
5. Make sure these pass locally:
   ```
   dotnet build dcad.slnx
   dotnet test --solution dcad.slnx
   dotnet format dcad.slnx --verify-no-changes
   ```

## Developer Certificate of Origin

By adding `Signed-off-by: Your Name <you@example.com>` to a commit you certify that you wrote the code or have
the right to submit it under the project license (https://developercertificate.org/). There is no CLA.

## Development environment

See "Getting started" in the [README](README.md). The .NET SDK is installed locally in `./.dotnet`.
