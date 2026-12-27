# Testing

## Running

```sh
dotnet test Library.sln
```

## Tests

- `tests/PackageFixture.cs`: writes fixture projects to a temporary folder outside the repository, with no package references and never committed, and builds `.nupkg` files with `dotnet pack`. Includes a complete package with 0 `Error` findings and a package without symbols that produces `NPV012`.
- `tests/PackageValidatorTests.cs`: exercises `PackageValidator.Validate` against the fixture packages for the rules: `NPV001`–`NPV006` (nuspec metadata, readme/icon), `NPV010`–`NPV012` (SourceLink, `Reproducible`, symbols), `NPV020` (path traversal entries) and `NPV021` (entry count over `MaxEntries`).
- `tests/CliTests.cs`: exercises `Cli.Run` in-process with `TextWriter` streams: argument parsing, `--ignore`, `--format json`, exit codes, and text/JSON output.
- `tests/CliProcessTests.cs`: builds the project as an executable with `dotnet build src -c Cli -p:OutputType=Exe -p:UseAppHost=false -o <temporary folder>`, starts the resulting `Trysac.NugetPackageValidator.dll` with `dotnet` as a separate process, and asserts exit code and output.

`tests/Library.Tests.csproj` is the test project. Tests use no network and no remote service.
