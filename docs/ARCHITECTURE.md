# Architecture

## Overview

Trysac.NugetPackageValidator is a .NET class library with a CLI entry point that validates NuGet packages without extracting them.

## Key decisions

- Use `NuGet.Packaging` as the only runtime dependency for reading .nupkg files.
- Implement a minimal PE/COFF parser to inspect debug directories for the Reproducible entry and embedded PDBs.
- Assembly rules (`NPV010`–`NPV012`) apply only to managed assemblies (non-empty CLI header) under `lib/` or `ref/`; native DLLs and non-PE files are skipped.
- A PDB (embedded, in the package or in the sibling `.snupkg` at the same TFM-relative path) is accepted only when its portable PDB id (GUID and stamp) matches the assembly's CodeView debug directory entry.
- Detect SourceLink by scanning the PDB bytes for the well-known GUID `CC110556-A091-4D38-9FEC-25AB9A351A6A`.
- The CLI is built from the same project using a separate `Cli` configuration that sets `OutputType=Exe` and `UseAppHost=false`.

## Rules

- `NPV001`: missing description
- `NPV002`: missing license
- `NPV003`: missing readme
- `NPV004`: missing repository commit
- `NPV005`: missing projectUrl
- `NPV006`: readme/icon file missing from package
- `NPV010`: assembly lacks SourceLink in PDB
- `NPV011`: assembly lacks Reproducible debug directory entry
- `NPV012`: assembly lacks symbols
- `NPV020`: entry path contains `..`
- `NPV021`: package entry count exceeds maximum

## Security

- `MaxEntries` limits the number of entries (default 10,000).
- Each inspected entry is read with a 64 MiB cap, the total inspected data is capped at 256 MiB, and embedded PDB decompression is capped at 64 MiB (including the declared uncompressed size), so crafted archives cannot exhaust memory.
- PE and debug directory offsets are bounds-checked with 64-bit arithmetic.
- Path traversal entries are detected and reported.
- No files are extracted to disk.
