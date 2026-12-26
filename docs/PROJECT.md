# Project

## Objective

Validate NuGet packages before release: metadata, readme, licence, SourceLink, deterministic build and symbols, with text and JSON output. The library exposes `PackageValidator.Validate`, `ValidationReport`, `Finding` and `ValidatorOptions`; the CLI is the same project built with the `Cli` configuration and calls `Cli.Run`.

## Scope

- Rules `NPV001`–`NPV006` for nuspec metadata and missing readme or icon files.
- Rules `NPV010`–`NPV012` for SourceLink, `Reproducible` debug entries and symbols in managed assemblies under `lib/` or `ref/`.
- Rules `NPV020`–`NPV021` for path traversal entries and entry-count limits.
- Package reading with `NuGet.Packaging`; PE and PDB inspection by the in-repository `PeReader`.
- Text and JSON CLI output, `--ignore` and `--format`, exit codes 0, 1 and 2.
- No extraction of package files to disk.

## Out of scope

- Publishing packages.
- Signature checks against a certificate authority.
- API compatibility checks.
