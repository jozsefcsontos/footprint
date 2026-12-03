# Changelog

All notable changes to this project are documented here. The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and the project uses [Semantic Versioning](https://semver.org/).

## [Unreleased]

## [0.1.0] - 2026-12-03

### Added

- `footprint.ps1`: a syntax-only analysis of a C# codebase that uses constructor injection, compiled at runtime with the Roslyn that ships with PowerShell 7.4 or later.
- Context cost per entry point: A (methods reached), B (files on the call path) and C (constructor-dependency closure), in tokens, with call depth, modules and DbContexts reached, and the call tree.
- Entry point rules by class name, project, base list, source content and method name, at method or class granularity. Minimal API lambdas are supported through `lambdaDepsInvocation`.
- Module rules (by project, path, class name and namespace), the module dependency matrix, fan-in and fan-out per class, and configurable counters.
- Co-change from git: the files, projects and lines touched per merged change, with and without tests.
- Output per snapshot: `graph.json`, `report.md`, and `index.html`, a local viewer with no server and light and dark modes.
- `-Init`: writes a starter config. It classifies projects, maps one module per project, detects entry points and the git merge convention, and writes notes.

[Unreleased]: https://github.com/jozsefcsontos/footprint/compare/v0.1.0...HEAD
[0.1.0]: https://github.com/jozsefcsontos/footprint/releases/tag/v0.1.0
