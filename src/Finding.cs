namespace Trysac.NugetPackageValidator;

/// <summary>A single validation finding.</summary>
/// <param name="RuleId">Rule identifier, e.g. NPV001.</param>
/// <param name="Severity">Severity of the finding.</param>
/// <param name="Message">Human-readable description.</param>
public sealed record Finding(string RuleId, Severity Severity, string Message);
