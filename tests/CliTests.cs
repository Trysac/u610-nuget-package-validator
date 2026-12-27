using System.Text.Json;
using Xunit;

namespace Trysac.NugetPackageValidator.Tests;

/// <summary>Tests for <see cref="Cli"/>.</summary>
public class CliTests : IClassFixture<PackageFixture>
{
    private static readonly string[] MissingIgnoreArgs = new[] { "--ignore" };
    private static readonly string[] MissingFormatArgs = new[] { "--format" };
    private static readonly string[] IgnoreWithoutPackagePathArgs = new[] { "--ignore", "NPV001" };
    private static readonly string[] MultiplePackageArgs = new[] { "a.nupkg", "b.nupkg" };

    private readonly PackageFixture _fixture;

    public CliTests(PackageFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public void RunWithErrorsExit1TextOutput()
    {
        var stdout = new StringWriter();
        var stderr = new StringWriter();
        int code = Cli.Run(new[] { _fixture.NoSymbolsPackagePath }, stdout, stderr);
        Assert.Equal(1, code);
        Assert.Contains("NPV012", stdout.ToString());
        Assert.Empty(stderr.ToString());
    }

    [Fact]
    public void RunNoErrorsExit0()
    {
        var stdout = new StringWriter();
        var stderr = new StringWriter();
        int code = Cli.Run(new[] { _fixture.CompletePackagePath }, stdout, stderr);
        Assert.Equal(0, code);
        Assert.Empty(stdout.ToString());
        Assert.Empty(stderr.ToString());
    }

    [Fact]
    public void RunInvalidPackageExit2ErrorOnStderr()
    {
        string invalidPath = Path.GetTempFileName();
        File.WriteAllText(invalidPath, "not a zip");
        try
        {
            var stdout = new StringWriter();
            var stderr = new StringWriter();
            int code = Cli.Run(new[] { invalidPath }, stdout, stderr);
            Assert.Equal(2, code);
            Assert.Contains("not a NuGet package", stderr.ToString());
            Assert.Empty(stdout.ToString());
        }
        finally
        {
            File.Delete(invalidPath);
        }
    }

    [Fact]
    public void RunFolderExit2()
    {
        string folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        Directory.CreateDirectory(folder);
        try
        {
            var stdout = new StringWriter();
            var stderr = new StringWriter();
            int code = Cli.Run(new[] { folder }, stdout, stderr);
            Assert.Equal(2, code);
            Assert.Contains("folder", stderr.ToString());
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    [Fact]
    public void RunJsonFormatOutputsJson()
    {
        var stdout = new StringWriter();
        var stderr = new StringWriter();
        int code = Cli.Run(new[] { "--format", "json", _fixture.NoSymbolsPackagePath }, stdout, stderr);
        Assert.Equal(1, code);
        string json = stdout.ToString();
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        Assert.Equal("NoSymbols.Package", root.GetProperty("package").GetString());
        Assert.Equal("1.0.0", root.GetProperty("version").GetString());
        Assert.True(root.GetProperty("findings").GetArrayLength() > 0, "--format json should list findings");
    }

    [Fact]
    public void RunCompletePackageCopyNamedANupkgExit0()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        try
        {
            string aPath = Path.Combine(tempDir, "a.nupkg");
            File.Copy(_fixture.CompletePackagePath, aPath);
            var stdout = new StringWriter();
            var stderr = new StringWriter();
            int code = Cli.Run(new[] { aPath }, stdout, stderr);
            Assert.True(code == 0, "nuget-package-validator a.nupkg should exit with 0 on a complete package");
            Assert.Empty(stdout.ToString());
            Assert.Empty(stderr.ToString());
        }
        finally
        {
            Directory.Delete(tempDir, true);
        }
    }

    [Fact]
    public void RunIgnoreNpv005ExcludesFinding()
    {
        var stdout = new StringWriter();
        var stderr = new StringWriter();
        int code = Cli.Run(new[] { "--ignore", "NPV005", _fixture.MissingMetadataPackagePath }, stdout, stderr);
        Assert.DoesNotContain("NPV005", stdout.ToString());
        Assert.True(code == 1, "--ignore NPV005 should leave the other errors");
    }

    [Fact]
    public void RunIgnoreRuleExcludesFindings()
    {
        var stdout = new StringWriter();
        var stderr = new StringWriter();
        int code = Cli.Run(new[] { "--ignore", "NPV012", _fixture.NoSymbolsPackagePath }, stdout, stderr);
        // since NPV012 is the only error, after ignore, no errors, exit 0
        Assert.Equal(0, code);
        Assert.DoesNotContain("NPV012", stdout.ToString());
    }

    [Fact]
    public void RunNoArgsPrintsUsageExit2()
    {
        var stdout = new StringWriter();
        var stderr = new StringWriter();
        int code = Cli.Run(Array.Empty<string>(), stdout, stderr);
        Assert.Equal(2, code);
        Assert.Contains("Usage:", stderr.ToString());
    }

    [Fact]
    public void RunUnsupportedFormatExit2()
    {
        var stdout = new StringWriter();
        var stderr = new StringWriter();
        int code = Cli.Run(new[] { "--format", "xml", _fixture.CompletePackagePath }, stdout, stderr);
        Assert.Equal(2, code);
        Assert.Contains("Unsupported format", stderr.ToString());
    }

    [Fact]
    public void RunMissingIgnoreValueExit2()
    {
        var stdout = new StringWriter();
        var stderr = new StringWriter();
        int code = Cli.Run(MissingIgnoreArgs, stdout, stderr);
        Assert.Equal(2, code);
        Assert.Contains("Missing value for --ignore", stderr.ToString());
    }

    [Fact]
    public void RunMissingFormatValueExit2()
    {
        var stdout = new StringWriter();
        var stderr = new StringWriter();
        int code = Cli.Run(MissingFormatArgs, stdout, stderr);
        Assert.Equal(2, code);
        Assert.Contains("Missing value for --format", stderr.ToString());
        Assert.Empty(stdout.ToString());
    }

    [Fact]
    public void RunIgnoreWithoutPackagePathExit2()
    {
        var stdout = new StringWriter();
        var stderr = new StringWriter();
        int code = Cli.Run(IgnoreWithoutPackagePathArgs, stdout, stderr);
        Assert.Equal(2, code);
        Assert.Contains("Package path is required", stderr.ToString());
        Assert.Empty(stdout.ToString());
    }

    [Fact]
    public void RunNonExistentPackagePathExit2()
    {
        string missing = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".nupkg");
        var stdout = new StringWriter();
        var stderr = new StringWriter();
        int code = Cli.Run(new[] { missing }, stdout, stderr);
        Assert.Equal(2, code);
        Assert.NotEmpty(stderr.ToString());
        Assert.Empty(stdout.ToString());
    }

    [Fact]
    public void RunJsonFormatIncludesSeverityField()
    {
        var stdout = new StringWriter();
        var stderr = new StringWriter();
        int code = Cli.Run(new[] { "--format", "json", _fixture.NoSymbolsPackagePath }, stdout, stderr);
        Assert.Equal(1, code);
        Assert.Empty(stderr.ToString());
        using var doc = JsonDocument.Parse(stdout.ToString());
        var finding = doc.RootElement.GetProperty("findings")[0];
        Assert.Equal("error", finding.GetProperty("severity").GetString());
        Assert.False(string.IsNullOrEmpty(finding.GetProperty("ruleId").GetString()));
        Assert.False(string.IsNullOrEmpty(finding.GetProperty("message").GetString()));
    }

    [Fact]
    public void RunMultiplePackagePathsExit2()
    {
        var stdout = new StringWriter();
        var stderr = new StringWriter();
        int code = Cli.Run(MultiplePackageArgs, stdout, stderr);
        Assert.Equal(2, code);
        Assert.Contains("Only one package path allowed", stderr.ToString());
    }
}
