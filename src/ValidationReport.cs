namespace Trysac.NugetPackageValidator;

/// <summary>Result of validating a NuGet package.</summary>
public sealed class ValidationReport
{
    /// <summary>Package identifier from the nuspec.</summary>
    public string Package { get; init; } = string.Empty;

    /// <summary>Package version from the nuspec.</summary>
    public string Version { get; init; } = string.Empty;

    /// <summary>Findings discovered during validation.</summary>
    public IReadOnlyList<Finding> Findings { get; init; } = Array.Empty<Finding>();
}
