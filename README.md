# Trysac.NugetPackageValidator

Validates NuGet packages before release: metadata, readme, licence, SourceLink, deterministic build and symbols, with text and JSON output.

## Installation

The package is not published; build it from the repository. As a CLI executable:

```bash
dotnet build src -c Cli -p:OutputType=Exe -p:UseAppHost=false -o ./artifacts/tool
```

To pack it as a global tool (the tool command is `nuget-package-validator`):

```bash
dotnet pack src -c Cli -p:OutputType=Exe -p:UseAppHost=false -p:PackAsTool=true -p:ToolCommandName=nuget-package-validator -o ./artifacts/nupkg
dotnet tool install --global --add-source ./artifacts/nupkg Trysac.NugetPackageValidator
```

The project is a class library; `src/Program.cs` defines `static int Main(string[] args)` and calls `Cli.Run(args, stdout, stderr)`. The executable is the same project built with the `Cli` configuration.

## Usage

After the repository build:

```bash
dotnet ./artifacts/tool/Trysac.NugetPackageValidator.dll a.nupkg
```

With the global tool installed: `nuget-package-validator a.nupkg`.

From code:

```csharp
using System;
using Trysac.NugetPackageValidator;

var report = PackageValidator.Validate("mypackage.nupkg");
foreach (var finding in report.Findings)
{
    Console.WriteLine($"{finding.RuleId} {finding.Severity}: {finding.Message}");
}
```

Exit codes from `Cli.Run`: `0` no errors, `1` errors found, `2` input/usage error (including a file that is not a NuGet package).

Options:
- `--ignore RULEID` — skip a rule; repeatable.
- `--format text|json` — output format; default `text`. JSON prints `package`, `version`, `findings`.

Public API (`namespace Trysac.NugetPackageValidator`):
- `PackageValidator.Validate(string packagePath, ValidatorOptions? options = null)` returns `ValidationReport` (`Package`, `Version`, `Findings`). Throws `ArgumentNullException` for null or whitespace, `ArgumentException` for a directory, `FileNotFoundException` when the file is missing, and `InvalidDataException` when the file is not a valid NuGet package.
- `Finding` exposes `RuleId`, `Severity` (`Error`, `Warning`) and `Message`.
- `ValidatorOptions` has `MaxEntries` (default 10,000) and `IgnoredRuleIds` (case-insensitive).
- `Cli.Run(string[] args, TextWriter stdout, TextWriter stderr)` returns the exit code.

Rules: `NPV001` missing description, `NPV002` missing license, `NPV003` missing readme, `NPV004` missing repository commit, `NPV005` missing projectUrl, `NPV006` readme/icon path named in the nuspec but absent from the package, `NPV010` assembly lacks SourceLink data in its portable PDB, `NPV011` assembly lacks the `Reproducible` debug directory entry, `NPV012` assembly lacks symbols, `NPV020` entry path contains `..`, `NPV021` entry count exceeds `MaxEntries`.

Limits: files are read in place and never extracted to disk. Each inspected entry is capped at 64 MiB, total inspected data at 256 MiB, and embedded PDB decompression at 64 MiB (including the declared uncompressed size). Assembly rules apply only to managed assemblies under `lib/` or `ref/`; native DLLs and non-PE files are skipped. A PDB is accepted only when its portable PDB id (GUID and stamp) matches the assembly CodeView entry; SourceLink is detected by the GUID `CC110556-A091-4D38-9FEC-25AB9A351A6A` in the PDB bytes.

See [docs/SECURITY.md](docs/SECURITY.md) for the threat model.

## How to verify

Run the test suite:

```bash
dotnet test Library.sln
```

Build a fixture package and validate it (from the repository root):

```bash
# from the repository root
dotnet build src -c Cli -p:OutputType=Exe -p:UseAppHost=false -o ./artifacts/tool

# create a fixture package in a temporary folder outside the repository
rm -rf /tmp/fixture && mkdir -p /tmp/fixture
cd /tmp/fixture
dotnet new classlib -n TestPackage
cd TestPackage
# add metadata to TestPackage.csproj (description, license, readme, repository with commit, projectUrl)
dotnet pack -o out

# back in the repository root, validate the generated nupkg
cd -
dotnet ./artifacts/tool/Trysac.NugetPackageValidator.dll /tmp/fixture/TestPackage/out/TestPackage.1.0.0.nupkg
```

## License

MIT
