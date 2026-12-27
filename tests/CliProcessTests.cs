using System.Diagnostics;
using Xunit;

namespace Trysac.NugetPackageValidator.Tests;

/// <summary>Tests that build the CLI configuration and run it as a separate process.</summary>
public class CliProcessTests : IClassFixture<PackageFixture>
{
    private readonly PackageFixture _fixture;

    public CliProcessTests(PackageFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public void BuildAndRunCliExitCodeMatchesFindings()
    {
        string outputDir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(outputDir);
        try
        {
            // Build CLI configuration
            var buildPsi = new ProcessStartInfo("dotnet", $"build src -c Cli -p:OutputType=Exe -p:UseAppHost=false -o \"{outputDir}\"")
            {
                WorkingDirectory = FindRepositoryRoot(),
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
            };
            using (var buildProcess = Process.Start(buildPsi)!)
            {
                buildProcess.WaitForExit();
                Assert.Equal(0, buildProcess.ExitCode);
            }

            string dllPath = Path.Combine(outputDir, "Trysac.NugetPackageValidator.dll");
            Assert.True(File.Exists(dllPath));

            // Run with a package that has errors
            var runPsi = new ProcessStartInfo("dotnet", $"\"{dllPath}\" \"{_fixture.NoSymbolsPackagePath}\"")
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
            };
            using (var process = Process.Start(runPsi)!)
            {
                string stdout = process.StandardOutput.ReadToEnd();
                string stderr = process.StandardError.ReadToEnd();
                process.WaitForExit();
                Assert.Equal(1, process.ExitCode);
                Assert.Contains("NPV012", stdout);
                Assert.Empty(stderr);
            }

            // Run with a complete package
            runPsi = new ProcessStartInfo("dotnet", $"\"{dllPath}\" \"{_fixture.CompletePackagePath}\"")
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
            };
            using (var process = Process.Start(runPsi)!)
            {
                string stdout = process.StandardOutput.ReadToEnd();
                string stderr = process.StandardError.ReadToEnd();
                process.WaitForExit();
                Assert.Equal(0, process.ExitCode);
                Assert.Empty(stdout);
                Assert.Empty(stderr);
            }
        }
        finally
        {
            if (Directory.Exists(outputDir))
            {
                Directory.Delete(outputDir, true);
            }
        }
    }

    private static string FindRepositoryRoot()
    {
        string dir = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(dir, "Library.sln")))
        {
            dir = Path.GetDirectoryName(dir)!;
            if (dir == null)
            {
                throw new DirectoryNotFoundException("Repository root not found.");
            }
        }
        return dir;
    }
}
