using System.Diagnostics;
using System.IO.Compression;

namespace Trysac.NugetPackageValidator.Tests;

/// <summary>Builds fixture .nupkg files in a temporary directory.</summary>
public sealed class PackageFixture : IDisposable
{
    public string TempDir { get; }
    public string CompletePackagePath { get; }
    public string NoSymbolsPackagePath { get; }
    public string MissingSourceLinkPackagePath { get; }
    public string NonReproduciblePackagePath { get; }
    public string EmbeddedNoSourceLinkPackagePath { get; }
    public string MissingReadmeIconPackagePath { get; }
    public string PathTraversalPackagePath { get; }
    public string TooManyEntriesPackagePath { get; }
    public string MissingMetadataPackagePath { get; }
    public string MissingLicensePackagePath { get; }
    public string MissingReadmePackagePath { get; }
    public string MissingRepositoryCommitPackagePath { get; }
    public string NativeLibraryPackagePath { get; }

    public PackageFixture()
    {
        TempDir = Path.Combine(Path.GetTempPath(), "nupkg-validator-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(TempDir);

        CompletePackagePath = BuildCompletePackage();
        NoSymbolsPackagePath = BuildNoSymbolsPackage();
        MissingSourceLinkPackagePath = BuildMissingSourceLinkPackage();
        NonReproduciblePackagePath = BuildNonReproduciblePackage();
        EmbeddedNoSourceLinkPackagePath = BuildEmbeddedNoSourceLinkPackage();
        MissingReadmeIconPackagePath = BuildMissingReadmeIconPackage();
        PathTraversalPackagePath = BuildPathTraversalPackage();
        TooManyEntriesPackagePath = BuildTooManyEntriesPackage();
        MissingMetadataPackagePath = BuildMissingMetadataPackage();
        MissingLicensePackagePath = BuildMissingLicensePackage();
        MissingReadmePackagePath = BuildMissingReadmePackage();
        MissingRepositoryCommitPackagePath = BuildMissingRepositoryCommitPackage();
        NativeLibraryPackagePath = BuildNativeLibraryPackage();
    }

    private string BuildNativeLibraryPackage()
    {
        return BuildNuspecPackage("nativelibrary", "NativeLibrary.nupkg",
            "<?xml version=\"1.0\"?>\n" +
            "<package xmlns=\"http://schemas.microsoft.com/packaging/2013/05/nuspec.xsd\">\n" +
            "  <metadata>\n" +
            "    <id>NativeLibrary.Package</id>\n" +
            "    <version>1.0.0</version>\n" +
            "    <description>A package with a native library</description>\n" +
            "    <license type=\"expression\">MIT</license>\n" +
            "    <readme>README.md</readme>\n" +
            "    <repository type=\"git\" url=\"https://example.com/repo\" commit=\"abc123\" />\n" +
            "    <projectUrl>https://example.com</projectUrl>\n" +
            "  </metadata>\n" +
            "</package>", ("README.md", "# Native Library Package"), ("lib/net10.0/native.dll", "not a PE image"));
    }

    private string BuildCompletePackage()
    {
        string projectDir = Path.Combine(TempDir, "complete");
        Directory.CreateDirectory(projectDir);
        File.WriteAllText(Path.Combine(projectDir, "Complete.csproj"),
            "<Project Sdk=\"Microsoft.NET.Sdk\">\n" +
            "  <PropertyGroup>\n" +
            "    <TargetFramework>net10.0</TargetFramework>\n" +
            "    <PackageId>Complete.Package</PackageId>\n" +
            "    <Version>1.0.0</Version>\n" +
            "    <Description>Test package</Description>\n" +
            "    <PackageLicenseExpression>MIT</PackageLicenseExpression>\n" +
            "    <PackageReadmeFile>README.md</PackageReadmeFile>\n" +
            "    <RepositoryUrl>https://github.com/example/complete-package</RepositoryUrl>\n" +
            "    <RepositoryCommit>abc123</RepositoryCommit>\n" +
            "    <PublishRepositoryUrl>true</PublishRepositoryUrl>\n" +
            "    <PackageProjectUrl>https://example.com</PackageProjectUrl>\n" +
            "    <PackageIcon>icon.png</PackageIcon>\n" +
            "    <Deterministic>true</Deterministic>\n" +
            "    <DebugType>embedded</DebugType>\n" +
            "    <EnableSourceLink>false</EnableSourceLink>\n" +
            "    <SourceLink>$(MSBuildProjectDirectory)/sourcelink.json</SourceLink>\n" +
            "  </PropertyGroup>\n" +
            "  <ItemGroup>\n" +
            "    <None Include=\"README.md\" Pack=\"true\" PackagePath=\"/\" />\n" +
            "    <None Include=\"icon.png\" Pack=\"true\" PackagePath=\"/\" />\n" +
            "    <SourceLink Include=\"$(MSBuildProjectDirectory)/sourcelink.json\" />\n" +
            "  </ItemGroup>\n" +
            "</Project>");
        File.WriteAllText(Path.Combine(projectDir, "README.md"), "# Complete Package");
        File.WriteAllBytes(Path.Combine(projectDir, "icon.png"), new byte[] { 0x89, 0x50, 0x4E, 0x47 });
        File.WriteAllText(Path.Combine(projectDir, "Class1.cs"), "public class Class1 { public int Value => 42; }");
        string sourcePath = Path.Combine(projectDir, "Class1.cs").Replace("\\", "\\\\");
        File.WriteAllText(Path.Combine(projectDir, "sourcelink.json"),
            $"{{\"documents\":{{\"{sourcePath}\":\"https://raw.githubusercontent.com/example/complete-package/abc123/*\"}}}}");
        RunGit(projectDir, "init");
        RunGit(projectDir, "add .");
        RunGit(projectDir, "-c user.email=test@example.com -c user.name=Test commit -m init");
        string outDir = Path.Combine(projectDir, "out");
        Directory.CreateDirectory(outDir);
        RunDotnet(projectDir, $"pack -o \"{outDir}\"");
        return Directory.GetFiles(outDir, "*.nupkg")[0];
    }

    private string BuildNoSymbolsPackage()
    {
        string projectDir = Path.Combine(TempDir, "nosymbols");
        Directory.CreateDirectory(projectDir);
        File.WriteAllText(Path.Combine(projectDir, "NoSymbols.csproj"),
            "<Project Sdk=\"Microsoft.NET.Sdk\">\n" +
            "  <PropertyGroup>\n" +
            "    <TargetFramework>net10.0</TargetFramework>\n" +
            "    <PackageId>NoSymbols.Package</PackageId>\n" +
            "    <Version>1.0.0</Version>\n" +
            "    <Description>Test package without symbols</Description>\n" +
            "    <PackageLicenseExpression>MIT</PackageLicenseExpression>\n" +
            "    <PackageReadmeFile>README.md</PackageReadmeFile>\n" +
            "    <RepositoryUrl>https://example.com/repo</RepositoryUrl>\n" +
            "    <RepositoryCommit>abc123</RepositoryCommit>\n" +
            "    <PackageProjectUrl>https://example.com</PackageProjectUrl>\n" +
            "    <Deterministic>true</Deterministic>\n" +
            "    <DebugType>portable</DebugType>\n" +
            "    <IncludeSymbols>false</IncludeSymbols>\n" +
            "  </PropertyGroup>\n" +
            "  <ItemGroup>\n" +
            "    <None Include=\"README.md\" Pack=\"true\" PackagePath=\"/\" />\n" +
            "  </ItemGroup>\n" +
            "</Project>");
        File.WriteAllText(Path.Combine(projectDir, "README.md"), "# No Symbols Package");
        File.WriteAllText(Path.Combine(projectDir, "Class1.cs"), "public class Class1 { }");
        string outDir = Path.Combine(projectDir, "out");
        Directory.CreateDirectory(outDir);
        RunDotnet(projectDir, $"pack -o \"{outDir}\"");
        return Directory.GetFiles(outDir, "*.nupkg")[0];
    }

    private string BuildMissingSourceLinkPackage()
    {
        string projectDir = Path.Combine(TempDir, "missingsourcelink");
        Directory.CreateDirectory(projectDir);
        File.WriteAllText(Path.Combine(projectDir, "MissingSourceLink.csproj"),
            "<Project Sdk=\"Microsoft.NET.Sdk\">\n" +
            "  <PropertyGroup>\n" +
            "    <TargetFramework>net10.0</TargetFramework>\n" +
            "    <PackageId>MissingSourceLink.Package</PackageId>\n" +
            "    <Version>1.0.0</Version>\n" +
            "    <Deterministic>true</Deterministic>\n" +
            "    <DebugType>portable</DebugType>\n" +
            "    <AllowedOutputExtensionsInPackageBuildOutputFolder>$(AllowedOutputExtensionsInPackageBuildOutputFolder);.pdb</AllowedOutputExtensionsInPackageBuildOutputFolder>\n" +
            "  </PropertyGroup>\n" +
            "</Project>");
        File.WriteAllText(Path.Combine(projectDir, "Class1.cs"), "public class Class1 { }");
        string outDir = Path.Combine(projectDir, "out");
        Directory.CreateDirectory(outDir);
        RunDotnet(projectDir, $"pack -o \"{outDir}\"");
        return Directory.GetFiles(outDir, "*.nupkg")[0];
    }

    private string BuildNonReproduciblePackage()
    {
        string projectDir = Path.Combine(TempDir, "nonreproducible");
        Directory.CreateDirectory(projectDir);
        File.WriteAllText(Path.Combine(projectDir, "NonReproducible.csproj"),
            "<Project Sdk=\"Microsoft.NET.Sdk\">\n" +
            "  <PropertyGroup>\n" +
            "    <TargetFramework>net10.0</TargetFramework>\n" +
            "    <PackageId>NonReproducible.Package</PackageId>\n" +
            "    <Version>1.0.0</Version>\n" +
            "    <Deterministic>false</Deterministic>\n" +
            "    <DebugType>none</DebugType>\n" +
            "  </PropertyGroup>\n" +
            "</Project>");
        File.WriteAllText(Path.Combine(projectDir, "Class1.cs"), "public class Class1 { }");
        string outDir = Path.Combine(projectDir, "out");
        Directory.CreateDirectory(outDir);
        RunDotnet(projectDir, $"pack -o \"{outDir}\"");
        return Directory.GetFiles(outDir, "*.nupkg")[0];
    }

    private string BuildEmbeddedNoSourceLinkPackage()
    {
        string projectDir = Path.Combine(TempDir, "embeddednosourcelink");
        Directory.CreateDirectory(projectDir);
        File.WriteAllText(Path.Combine(projectDir, "EmbeddedNoSourceLink.csproj"),
            "<Project Sdk=\"Microsoft.NET.Sdk\">\n" +
            "  <PropertyGroup>\n" +
            "    <TargetFramework>net10.0</TargetFramework>\n" +
            "    <PackageId>EmbeddedNoSourceLink.Package</PackageId>\n" +
            "    <Version>1.0.0</Version>\n" +
            "    <Deterministic>true</Deterministic>\n" +
            "    <DebugType>embedded</DebugType>\n" +
            "  </PropertyGroup>\n" +
            "</Project>");
        File.WriteAllText(Path.Combine(projectDir, "Class1.cs"), "public class Class1 { }");
        string outDir = Path.Combine(projectDir, "out");
        Directory.CreateDirectory(outDir);
        RunDotnet(projectDir, $"pack -o \"{outDir}\"");
        return Directory.GetFiles(outDir, "*.nupkg")[0];
    }

    private string BuildMissingReadmeIconPackage()
    {
        return BuildNuspecPackage("missingreadmeicon", "MissingReadmeIcon.nupkg",
            "<?xml version=\"1.0\"?>\n" +
            "<package xmlns=\"http://schemas.microsoft.com/packaging/2013/05/nuspec.xsd\">\n" +
            "  <metadata>\n" +
            "    <id>MissingReadmeIcon.Package</id>\n" +
            "    <version>1.0.0</version>\n" +
            "    <description>A package</description>\n" +
            "    <license type=\"expression\">MIT</license>\n" +
            "    <readme>missing-readme.md</readme>\n" +
            "    <icon>missing-icon.png</icon>\n" +
            "    <repository type=\"git\" url=\"https://example.com/repo\" commit=\"abc123\" />\n" +
            "    <projectUrl>https://example.com</projectUrl>\n" +
            "  </metadata>\n" +
            "</package>");
    }

    private string BuildPathTraversalPackage()
    {
        string projectDir = Path.Combine(TempDir, "pathtraversal");
        Directory.CreateDirectory(projectDir);
        string outputPath = Path.Combine(projectDir, "PathTraversal.nupkg");
        using (var zip = ZipFile.Open(outputPath, ZipArchiveMode.Create))
        {
            var entry = zip.CreateEntry("../evil.dll");
            using (var writer = new StreamWriter(entry.Open()))
            {
                writer.Write("evil");
            }
            // also include a nuspec so package reader can open
            var nuspecEntry = zip.CreateEntry("Package.nuspec");
            using (var nuspecWriter = new StreamWriter(nuspecEntry.Open()))
            {
                nuspecWriter.Write("<?xml version=\"1.0\"?>\n<package xmlns=\"http://schemas.microsoft.com/packaging/2013/05/nuspec.xsd\"><metadata><id>PathTraversal.Package</id><version>1.0.0</version><description>Test</description><license type=\"expression\">MIT</license></metadata></package>");
            }
        }
        return outputPath;
    }

    private string BuildTooManyEntriesPackage()
    {
        string projectDir = Path.Combine(TempDir, "toomanyentries");
        Directory.CreateDirectory(projectDir);
        string outputPath = Path.Combine(projectDir, "TooManyEntries.nupkg");
        using (var zip = ZipFile.Open(outputPath, ZipArchiveMode.Create))
        {
            // include a nuspec and many dummy entries
            var nuspecEntry = zip.CreateEntry("Package.nuspec");
            using (var nuspecWriter = new StreamWriter(nuspecEntry.Open()))
            {
                nuspecWriter.Write("<?xml version=\"1.0\"?>\n<package xmlns=\"http://schemas.microsoft.com/packaging/2013/05/nuspec.xsd\"><metadata><id>TooManyEntries.Package</id><version>1.0.0</version><description>Test</description><license type=\"expression\">MIT</license></metadata></package>");
            }
            for (int i = 0; i < 1001; i++)
            {
                var entry = zip.CreateEntry($"dummy{i}.txt");
                using var writer = new StreamWriter(entry.Open());
                writer.Write("x");
            }
        }
        return outputPath;
    }

    private string BuildMissingMetadataPackage()
    {
        return BuildNuspecPackage("missingmetadata", "MissingMetadata.nupkg",
            "<?xml version=\"1.0\"?>\n" +
            "<package xmlns=\"http://schemas.microsoft.com/packaging/2013/05/nuspec.xsd\">\n" +
            "  <metadata>\n" +
            "    <id>MissingMetadata.Package</id>\n" +
            "    <version>1.0.0</version>\n" +
            "    <license type=\"expression\">MIT</license>\n" +
            "    <repository type=\"git\" url=\"https://example.com/repo\" commit=\"abc123\" />\n" +
            "  </metadata>\n" +
            "</package>");
    }

    private string BuildMissingLicensePackage()
    {
        return BuildNuspecPackage("missinglicense", "MissingLicense.nupkg",
            "<?xml version=\"1.0\"?>\n" +
            "<package xmlns=\"http://schemas.microsoft.com/packaging/2013/05/nuspec.xsd\">\n" +
            "  <metadata>\n" +
            "    <id>MissingLicense.Package</id>\n" +
            "    <version>1.0.0</version>\n" +
            "    <description>A package</description>\n" +
            "    <readme>README.md</readme>\n" +
            "    <repository type=\"git\" url=\"https://example.com/repo\" commit=\"abc123\" />\n" +
            "    <projectUrl>https://example.com</projectUrl>\n" +
            "  </metadata>\n" +
            "</package>", ("README.md", "# Missing License Package"));
    }

    private string BuildMissingReadmePackage()
    {
        return BuildNuspecPackage("missingreadme", "MissingReadme.nupkg",
            "<?xml version=\"1.0\"?>\n" +
            "<package xmlns=\"http://schemas.microsoft.com/packaging/2013/05/nuspec.xsd\">\n" +
            "  <metadata>\n" +
            "    <id>MissingReadme.Package</id>\n" +
            "    <version>1.0.0</version>\n" +
            "    <description>A package</description>\n" +
            "    <license type=\"expression\">MIT</license>\n" +
            "    <repository type=\"git\" url=\"https://example.com/repo\" commit=\"abc123\" />\n" +
            "    <projectUrl>https://example.com</projectUrl>\n" +
            "  </metadata>\n" +
            "</package>");
    }

    private string BuildMissingRepositoryCommitPackage()
    {
        return BuildNuspecPackage("missingrepositorycommit", "MissingRepositoryCommit.nupkg",
            "<?xml version=\"1.0\"?>\n" +
            "<package xmlns=\"http://schemas.microsoft.com/packaging/2013/05/nuspec.xsd\">\n" +
            "  <metadata>\n" +
            "    <id>MissingRepositoryCommit.Package</id>\n" +
            "    <version>1.0.0</version>\n" +
            "    <description>A package</description>\n" +
            "    <license type=\"expression\">MIT</license>\n" +
            "    <readme>README.md</readme>\n" +
            "    <repository type=\"git\" url=\"https://example.com/repo\" />\n" +
            "    <projectUrl>https://example.com</projectUrl>\n" +
            "  </metadata>\n" +
            "</package>", ("README.md", "# Missing Repository Commit Package"));
    }

    private string BuildNuspecPackage(string folderName, string fileName, string nuspecXml, params (string Path, string Content)[] extraEntries)
    {
        string projectDir = Path.Combine(TempDir, folderName);
        Directory.CreateDirectory(projectDir);
        string outputPath = Path.Combine(projectDir, fileName);
        using var zip = ZipFile.Open(outputPath, ZipArchiveMode.Create);
        var nuspecEntry = zip.CreateEntry("Package.nuspec");
        using (var writer = new StreamWriter(nuspecEntry.Open()))
        {
            writer.Write(nuspecXml);
        }

        foreach (var (path, content) in extraEntries)
        {
            var entry = zip.CreateEntry(path);
            using var writer = new StreamWriter(entry.Open());
            writer.Write(content);
        }
        return outputPath;
    }

    private static void RunDotnet(string workingDir, string arguments)
    {
        var psi = new ProcessStartInfo("dotnet", arguments)
        {
            WorkingDirectory = workingDir,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        using var process = Process.Start(psi)!;
        string stdout = process.StandardOutput.ReadToEnd();
        string stderr = process.StandardError.ReadToEnd();
        process.WaitForExit();
        if (process.ExitCode != 0)
        {
            throw new InvalidOperationException($"dotnet {arguments} failed with exit {process.ExitCode}.\nstdout: {stdout}\nstderr: {stderr}");
        }
    }

    private static void RunGit(string workingDir, string arguments)
    {
        var psi = new ProcessStartInfo("git", arguments)
        {
            WorkingDirectory = workingDir,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        using var process = Process.Start(psi)!;
        string stdout = process.StandardOutput.ReadToEnd();
        string stderr = process.StandardError.ReadToEnd();
        process.WaitForExit();
        if (process.ExitCode != 0)
        {
            throw new InvalidOperationException($"git {arguments} failed with exit {process.ExitCode}.\nstdout: {stdout}\nstderr: {stderr}");
        }
    }

    public void Dispose()
    {
        if (!Directory.Exists(TempDir))
        {
            return;
        }

        try
        {
            Directory.Delete(TempDir, true);
        }
        catch (IOException)
        {
            // best effort cleanup
        }
        catch (UnauthorizedAccessException)
        {
            // best effort cleanup
        }
    }
}
