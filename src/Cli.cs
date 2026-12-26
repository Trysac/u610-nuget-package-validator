using System.Text.Json;

namespace Trysac.NugetPackageValidator;

/// <summary>Command line interface for the validator.</summary>
public static class Cli
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = false };

    /// <summary>Runs the CLI with the given arguments and streams.</summary>
    /// <param name="args">Command line arguments.</param>
    /// <param name="stdout">Standard output stream.</param>
    /// <param name="stderr">Standard error stream.</param>
    /// <returns>Exit code: 0 no errors, 1 errors found, 2 input/usage error.</returns>
    public static int Run(string[] args, TextWriter stdout, TextWriter stderr)
    {
        if (args.Length == 0)
        {
            stderr.WriteLine("Usage: nuget-package-validator [--ignore RULEID] [--format text|json] <package.nupkg>");
            return 2;
        }

        var ignoreRules = new List<string>();
        string format = "text";
        string? packagePath = null;

        for (int i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--ignore":
                    if (i + 1 >= args.Length)
                    {
                        stderr.WriteLine("Missing value for --ignore.");
                        return 2;
                    }
                    ignoreRules.Add(args[++i]);
                    break;
                case "--format":
                    if (i + 1 >= args.Length)
                    {
                        stderr.WriteLine("Missing value for --format.");
                        return 2;
                    }
                    format = args[++i];
                    if (format != "text" && format != "json")
                    {
                        stderr.WriteLine($"Unsupported format '{format}'.");
                        return 2;
                    }
                    break;
                default:
                    if (packagePath != null)
                    {
                        stderr.WriteLine("Only one package path allowed.");
                        return 2;
                    }
                    packagePath = args[i];
                    break;
            }
        }

        if (packagePath == null)
        {
            stderr.WriteLine("Package path is required.");
            return 2;
        }

        var options = new ValidatorOptions { IgnoredRuleIds = ignoreRules };
        try
        {
            var report = PackageValidator.Validate(packagePath, options);
            bool hasErrors = report.Findings.Any(f => f.Severity == Severity.Error);

            if (format == "json")
            {
                var json = new
                {
                    package = report.Package,
                    version = report.Version,
                    findings = report.Findings.Select(f => new
                    {
                        ruleId = f.RuleId,
                        severity = f.Severity.ToString().ToLowerInvariant(),
                        message = f.Message
                    })
                };
                stdout.WriteLine(JsonSerializer.Serialize(json, JsonOptions));
            }
            else
            {
                foreach (var f in report.Findings)
                {
                    stdout.WriteLine($"{f.RuleId}: {f.Message}");
                }
            }

            return hasErrors ? 1 : 0;
        }
        catch (ArgumentException ex)
        {
            stderr.WriteLine(ex.Message);
            return 2;
        }
        catch (FileNotFoundException ex)
        {
            stderr.WriteLine(ex.Message);
            return 2;
        }
        catch (InvalidDataException)
        {
            stderr.WriteLine("not a NuGet package");
            return 2;
        }
        catch (Exception ex)
        {
            stderr.WriteLine($"Unexpected error: {ex.Message}");
            return 2;
        }
    }
}
