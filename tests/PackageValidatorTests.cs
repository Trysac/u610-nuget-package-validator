using Xunit;

namespace Trysac.NugetPackageValidator.Tests;

/// <summary>Tests for <see cref="PackageValidator"/>.</summary>
public class PackageValidatorTests : IClassFixture<PackageFixture>
{
    private readonly PackageFixture _fixture;

    public PackageValidatorTests(PackageFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public void ValidateCompletePackageReturnsNoErrors()
    {
        var report = PackageValidator.Validate(_fixture.CompletePackagePath);
        Assert.Empty(report.Findings);
    }

    [Fact]
    public void ValidateMissingLicensePackageReturnsNPV002()
    {
        var report = PackageValidator.Validate(_fixture.MissingLicensePackagePath);
        Assert.Contains(report.Findings, f => f.RuleId == "NPV002");
    }

    [Fact]
    public void ValidateMissingReadmePackageReturnsNPV003()
    {
        var report = PackageValidator.Validate(_fixture.MissingReadmePackagePath);
        Assert.Contains(report.Findings, f => f.RuleId == "NPV003");
    }

    [Fact]
    public void ValidateMissingRepositoryCommitPackageReturnsNPV004()
    {
        var report = PackageValidator.Validate(_fixture.MissingRepositoryCommitPackagePath);
        Assert.Contains(report.Findings, f => f.RuleId == "NPV004");
    }

    [Fact]
    public void ValidateNoSymbolsPackageReturnsNPV012()
    {
        var report = PackageValidator.Validate(_fixture.NoSymbolsPackagePath);
        var finding = report.Findings.First(f => f.RuleId == "NPV012");
        Assert.Contains(".snupkg", finding.Message);
    }

    [Fact]
    public void ValidateMissingDescriptionAndProjectUrlReturnsNPV001AndNPV005()
    {
        ValidationReport report = PackageValidator.Validate(_fixture.MissingMetadataPackagePath);
        Assert.Contains(report.Findings, f => f.RuleId == "NPV001");
        Assert.Contains(report.Findings, f => f.RuleId == "NPV005");
    }

    [Fact]
    public void FixturePackagesBuiltWithDotnetPack()
    {
        Assert.True(File.Exists(_fixture.CompletePackagePath), "complete package built with dotnet pack");
        Assert.True(File.Exists(_fixture.NoSymbolsPackagePath), "no symbols package built with dotnet pack");
    }

    [Fact]
    public void ValidateMissingSourceLinkPackageReturnsNPV010()
    {
        var report = PackageValidator.Validate(_fixture.MissingSourceLinkPackagePath);
        Assert.Contains(report.Findings, f => f.RuleId == "NPV010");
    }

    [Fact]
    public void ValidateNonReproduciblePackageReturnsNPV011()
    {
        var report = PackageValidator.Validate(_fixture.NonReproduciblePackagePath);
        Assert.Contains(report.Findings, f => f.RuleId == "NPV011");
    }

    [Fact]
    public void ValidateEmbeddedNoSourceLinkPackageReturnsNPV010ButNotNPV012()
    {
        var report = PackageValidator.Validate(_fixture.EmbeddedNoSourceLinkPackagePath);
        Assert.Contains(report.Findings, f => f.RuleId == "NPV010");
        Assert.DoesNotContain(report.Findings, f => f.RuleId == "NPV012");
    }

    [Fact]
    public void ValidateMissingReadmeIconPackageReturnsNPV006()
    {
        var report = PackageValidator.Validate(_fixture.MissingReadmeIconPackagePath);
        Assert.Contains(report.Findings, f => f.RuleId == "NPV006");
    }

    [Fact]
    public void ValidatePathTraversalPackageReturnsNPV020()
    {
        var report = PackageValidator.Validate(_fixture.PathTraversalPackagePath);
        Assert.Contains(report.Findings, f => f.RuleId == "NPV020");
    }

    [Fact]
    public void ValidateTooManyEntriesPackageReturnsNPV021()
    {
        var options = new ValidatorOptions { MaxEntries = 1000 };
        var report = PackageValidator.Validate(_fixture.TooManyEntriesPackagePath, options);
        Assert.Contains(report.Findings, f => f.RuleId == "NPV021");
    }

    [Fact]
    public void ReportExposesPackageVersionAndFindingSeverity()
    {
        ValidationReport report = PackageValidator.Validate(_fixture.NoSymbolsPackagePath);
        Assert.Equal("NoSymbols.Package", report.Package);
        Assert.Equal("1.0.0", report.Version);
        Finding finding = report.Findings.First(f => f.RuleId == "NPV012");
        Assert.Equal(Severity.Error, finding.Severity);
        Assert.False(string.IsNullOrWhiteSpace(finding.Message));
    }

    [Fact]
    public void ValidatePackageWithNativeDllSkipsAssemblyRules()
    {
        ValidationReport report = PackageValidator.Validate(_fixture.NativeLibraryPackagePath);
        Assert.DoesNotContain(report.Findings, f =>
            f.RuleId == "NPV010" || f.RuleId == "NPV011" || f.RuleId == "NPV012");
    }

    [Fact]
    public void ValidateDoesNotExtractFilesToDisk()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        try
        {
            string copy = Path.Combine(tempDir, "a.nupkg");
            File.Copy(_fixture.CompletePackagePath, copy);
            ValidationReport report = PackageValidator.Validate(copy);
            Assert.Empty(report.Findings);
            Assert.Equal(new[] { copy }, Directory.GetFileSystemEntries(tempDir));
        }
        finally
        {
            Directory.Delete(tempDir, true);
        }
    }

    [Fact]
    public void ValidateMissingReadmeIconPackageReportsPaths()
    {
        ValidationReport report = PackageValidator.Validate(_fixture.MissingReadmeIconPackagePath);
        Assert.Contains(report.Findings, f => f.RuleId == "NPV006" && f.Message.Contains("missing-readme.md", StringComparison.Ordinal));
        Assert.Contains(report.Findings, f => f.RuleId == "NPV006" && f.Message.Contains("missing-icon.png", StringComparison.Ordinal));
    }

    [Fact]
    public void ValidateInvalidFileThrowsInvalidDataException()
    {
        string invalidPath = Path.GetTempFileName();
        File.WriteAllText(invalidPath, "not a zip");
        try
        {
            Assert.Throws<InvalidDataException>(() => PackageValidator.Validate(invalidPath));
        }
        finally
        {
            File.Delete(invalidPath);
        }
    }

    [Fact]
    public void ValidateFolderPathThrowsArgumentException()
    {
        string folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        Directory.CreateDirectory(folder);
        try
        {
            var ex = Assert.Throws<ArgumentException>(() => PackageValidator.Validate(folder));
            Assert.Contains("folder", ex.Message);
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    [Fact]
    public void ValidateIgnoreRuleOmitsFinding()
    {
        var options = new ValidatorOptions { IgnoredRuleIds = new[] { "NPV012" } };
        var report = PackageValidator.Validate(_fixture.NoSymbolsPackagePath, options);
        Assert.DoesNotContain(report.Findings, f => f.RuleId == "NPV012");
    }

    [Fact]
    public void ValidateNullPathThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => PackageValidator.Validate(null!));
    }

    [Fact]
    public void ValidateNonExistentPathThrowsFileNotFoundException()
    {
        Assert.Throws<FileNotFoundException>(() => PackageValidator.Validate("nonexistent.nupkg"));
    }
}
