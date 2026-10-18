# Security Policy

dcad opens project files, library packages and (later) plugins from other people, so file handling is
security-sensitive: archive extraction, schema validation, size limits and plugin loading are designed
defensively (see [docs/11-agent-guide.md](docs/11-agent-guide.md), rule 15).

## Supported versions

The project is pre-release; only the latest `main` is supported.

## Reporting a vulnerability

Please **do not open a public issue**. Use GitHub's private vulnerability reporting
("Security" tab → "Report a vulnerability") on this repository. Include steps to reproduce and the affected
version/commit. You will get an acknowledgement as soon as the maintainer can respond; this is a
volunteer project, so no response-time guarantee is given yet.
