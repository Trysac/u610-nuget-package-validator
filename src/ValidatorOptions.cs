namespace Trysac.NugetPackageValidator;

/// <summary>Options for package validation.</summary>
public sealed class ValidatorOptions
{
    /// <summary>Maximum allowed number of entries in the package. Default 10000.</summary>
    public int MaxEntries { get; init; } = 10000;

    /// <summary>Rule IDs to ignore (case-insensitive).</summary>
    public IReadOnlyCollection<string> IgnoredRuleIds { get; init; } = Array.Empty<string>();
}
