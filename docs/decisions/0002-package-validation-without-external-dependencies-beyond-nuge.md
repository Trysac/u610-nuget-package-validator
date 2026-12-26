# Package validation without external dependencies beyond NuGet.Packaging

Status: accepted (generated, pending human review)

## Context

Need to inspect SourceLink and Reproducible debug entries without introducing additional runtime dependencies.

## Decision

Implement a minimal PE/COFF parser and scan PDB bytes for the SourceLink GUID; use NuGet.Packaging for package reading.

## Consequences

Slightly more code to maintain, but keeps dependency footprint small and avoids network access at runtime.
