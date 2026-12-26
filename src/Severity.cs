namespace Trysac.NugetPackageValidator;

/// <summary>Severity of a validation finding.</summary>
public enum Severity
{
    /// <summary>An error that should block release.</summary>
    Error,

    /// <summary>A warning that does not block release.</summary>
    Warning,
}
