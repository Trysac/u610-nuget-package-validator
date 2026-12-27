# Security

## Threat model

The validator opens a local `.nupkg` file passed on the command line and reads its entries in place. It does not download, publish or extract package contents to disk.

Defended:
- Path traversal entries: an entry path containing `..` is reported as `NPV020`.
- Entry count denial of service: packages with more than `MaxEntries` entries (default 10,000) are reported as `NPV021`.
- Large entries and zip bombs: each inspected entry is read with a 64 MiB cap, total inspected data is capped at 256 MiB, and embedded PDB decompression is capped at 64 MiB including the declared uncompressed size; the deflate output is counted.
- Malformed PE files: PE and debug directory offsets and sizes are bounds-checked with 64-bit arithmetic; non-managed images are skipped.
- No files are written to disk.

Not defended:
- Signature verification against a certificate authority is out of scope.
- Publishing packages or uploading to a registry is out of scope.
- API compatibility between package versions is out of scope.
- The tool does not scan for vulnerabilities or secrets.
