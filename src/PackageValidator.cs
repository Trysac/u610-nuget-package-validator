using System.Buffers.Binary;
using System.IO.Compression;
using System.Reflection.Metadata;
using NuGet.Packaging;

namespace Trysac.NugetPackageValidator;

/// <summary>Validates NuGet packages against release readiness rules.</summary>
public static class PackageValidator
{
    private const long MaxEntryBytes = 64L * 1024 * 1024;
    private const long MaxTotalBytes = 256L * 1024 * 1024;
    private const int CodeViewEntryType = 2;
    private const int ReproducibleEntryType = 0x10;
    private const int EmbeddedPdbEntryType = 0x11;

    /// <summary>Validates a .nupkg file and returns a report.</summary>
    /// <param name="packagePath">Path to the .nupkg file.</param>
    /// <param name="options">Optional validation options.</param>
    /// <returns>Validation report.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="packagePath"/> is null or whitespace.</exception>
    /// <exception cref="ArgumentException"><paramref name="packagePath"/> is a directory.</exception>
    /// <exception cref="FileNotFoundException"><paramref name="packagePath"/> does not exist.</exception>
    /// <exception cref="InvalidDataException">The file is not a valid NuGet package.</exception>
    public static ValidationReport Validate(string packagePath, ValidatorOptions? options = null)
    {
        if (string.IsNullOrWhiteSpace(packagePath))
        {
            throw new ArgumentNullException(nameof(packagePath));
        }

        if (Directory.Exists(packagePath))
        {
            throw new ArgumentException("Input path is a folder, expected a file.", nameof(packagePath));
        }

        if (!File.Exists(packagePath))
        {
            throw new FileNotFoundException("Package file not found.", packagePath);
        }

        options ??= new ValidatorOptions();
        var findings = new List<Finding>();
        PackageArchiveReader? package = null;
        PackageArchiveReader? snupkgReader = null;

        try
        {
            package = new PackageArchiveReader(packagePath);
            var nuspec = package.NuspecReader;
            string packageId = nuspec.GetId();
            string version = nuspec.GetVersion()?.ToNormalizedString() ?? string.Empty;
            var entries = package.GetFiles().ToList();

            // Max entries
            if (entries.Count > options.MaxEntries)
            {
                findings.Add(new Finding("NPV021", Severity.Error,
                    $"Package contains {entries.Count} entries, exceeding the maximum of {options.MaxEntries}."));
            }

            // Path traversal
            foreach (var entry in entries)
            {
                if (entry.Split('/', '\\').Any(part => part == ".."))
                {
                    findings.Add(new Finding("NPV020", Severity.Error,
                        $"Entry path '{entry}' contains '..'."));
                }
            }

            // NPV001: description
            if (string.IsNullOrWhiteSpace(nuspec.GetDescription()))
            {
                findings.Add(new Finding("NPV001", Severity.Error, "Missing description."));
            }

            // NPV002: license
            var license = nuspec.GetLicenseMetadata();
            if (license == null)
            {
                findings.Add(new Finding("NPV002", Severity.Error, "Missing license."));
            }

            // NPV003: readme
            string readme = nuspec.GetReadme() ?? string.Empty;
            if (string.IsNullOrWhiteSpace(readme))
            {
                findings.Add(new Finding("NPV003", Severity.Error, "Missing readme."));
            }

            // NPV004: repository with commit
            var repository = nuspec.GetRepositoryMetadata();
            if (repository == null || string.IsNullOrWhiteSpace(repository.Commit))
            {
                findings.Add(new Finding("NPV004", Severity.Error, "Missing repository commit."));
            }

            // NPV005: projectUrl
            if (string.IsNullOrWhiteSpace(nuspec.GetProjectUrl()))
            {
                findings.Add(new Finding("NPV005", Severity.Error, "Missing projectUrl."));
            }

            // NPV006: readme/icon file existence
            if (!string.IsNullOrWhiteSpace(readme) && !entries.Contains(readme, StringComparer.OrdinalIgnoreCase))
            {
                findings.Add(new Finding("NPV006", Severity.Error, $"Readme file '{readme}' not found in package."));
            }

            string icon = nuspec.GetIcon() ?? string.Empty;
            if (!string.IsNullOrWhiteSpace(icon) && !entries.Contains(icon, StringComparer.OrdinalIgnoreCase))
            {
                findings.Add(new Finding("NPV006", Severity.Error, $"Icon file '{icon}' not found in package."));
            }

            // Assembly checks: only managed assemblies under lib/ or ref/ are inspected, so
            // native DLLs and non-assembly files are not reported by the symbol rules.
            var dllEntries = entries
                .Where(e => e.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
                .Where(e => e.StartsWith("lib/", StringComparison.OrdinalIgnoreCase) ||
                            e.StartsWith("ref/", StringComparison.OrdinalIgnoreCase))
                .ToList();
            if (dllEntries.Count > 0)
            {
                long totalBytesRead = 0;
                string siblingSnupkgPath = Path.ChangeExtension(packagePath, ".snupkg");
                if (File.Exists(siblingSnupkgPath))
                {
                    try { snupkgReader = new PackageArchiveReader(siblingSnupkgPath); }
                    catch { snupkgReader = null; }
                }

                foreach (var dllEntry in dllEntries)
                {
                    byte[] assemblyBytes;
                    using (var dllStream = package.GetStream(dllEntry))
                    {
                        assemblyBytes = ReadAllBytesCapped(dllStream, ref totalBytesRead);
                    }

                    if (!PeReader.IsManagedAssembly(assemblyBytes))
                    {
                        continue;
                    }

                    var debugEntries = PeReader.ReadDebugEntries(assemblyBytes);
                    var codeViewEntries = debugEntries.Where(e => e.Type == CodeViewEntryType).ToList();
                    bool hasReproducible = debugEntries.Any(e => e.Type == ReproducibleEntryType);
                    bool hasEmbeddedPdb = debugEntries.Any(e => e.Type == EmbeddedPdbEntryType);
                    byte[]? embeddedPdbBytes = null;
                    if (hasEmbeddedPdb)
                    {
                        var embedded = debugEntries.First(e => e.Type == EmbeddedPdbEntryType);
                        embeddedPdbBytes = TryExtractEmbeddedPdb(embedded.Data, ref totalBytesRead);
                    }

                    // NPV011: Reproducible
                    if (!hasReproducible)
                    {
                        findings.Add(new Finding("NPV011", Severity.Error,
                            $"Assembly '{dllEntry}' is not reproducible."));
                    }

                    // Locate the portable PDB: embedded, in the package, or in the sibling .snupkg.
                    // The PDB must have the same id as the CodeView entry of the assembly.
                    byte[]? pdbBytes = null;
                    if (embeddedPdbBytes != null && PdbMatchesCodeView(embeddedPdbBytes, codeViewEntries))
                    {
                        pdbBytes = embeddedPdbBytes;
                    }

                    string pdbEntryName = Path.ChangeExtension(dllEntry, ".pdb");
                    if (pdbBytes == null && entries.Contains(pdbEntryName, StringComparer.OrdinalIgnoreCase))
                    {
                        byte[] candidate;
                        using (var pdbStream = package.GetStream(pdbEntryName))
                        {
                            candidate = ReadAllBytesCapped(pdbStream, ref totalBytesRead);
                        }
                        if (PdbMatchesCodeView(candidate, codeViewEntries))
                        {
                            pdbBytes = candidate;
                        }
                    }

                    if (pdbBytes == null && snupkgReader != null)
                    {
                        var snupkgEntries = snupkgReader.GetFiles();
                        var pdbEntry = snupkgEntries.FirstOrDefault(f =>
                            string.Equals(f.Replace('\\', '/'), pdbEntryName, StringComparison.OrdinalIgnoreCase));
                        if (pdbEntry != null)
                        {
                            byte[] candidate;
                            using (var pdbStream = snupkgReader.GetStream(pdbEntry))
                            {
                                candidate = ReadAllBytesCapped(pdbStream, ref totalBytesRead);
                            }
                            if (PdbMatchesCodeView(candidate, codeViewEntries))
                            {
                                pdbBytes = candidate;
                            }
                        }
                    }

                    if (pdbBytes == null)
                    {
                        // NPV012: missing symbols.
                        findings.Add(new Finding("NPV012", Severity.Error,
                            $"Assembly '{dllEntry}' has no symbols: no embedded PDB of the same id and no PDB of the same id in package or .snupkg."));
                    }
                    else if (!ContainsSourceLink(pdbBytes))
                    {
                        // NPV010: SourceLink data in the portable PDB.
                        findings.Add(new Finding("NPV010", Severity.Error,
                            $"Assembly '{dllEntry}' has no SourceLink data in its portable PDB."));
                    }
                }
            }

            snupkgReader?.Dispose();

            var ignored = new HashSet<string>(options.IgnoredRuleIds ?? Array.Empty<string>(), StringComparer.OrdinalIgnoreCase);
            var filtered = findings.Where(f => !ignored.Contains(f.RuleId)).ToList();
            return new ValidationReport { Package = packageId, Version = version, Findings = filtered };
        }
        catch (Exception ex) when (ex is not ArgumentException and not FileNotFoundException)
        {
            throw new InvalidDataException("Not a NuGet package.", ex);
        }
        finally
        {
            package?.Dispose();
        }
    }

    private static byte[] ReadAllBytesCapped(Stream stream, ref long totalBytesRead)
    {
        using var output = new MemoryStream();
        byte[] buffer = new byte[81920];
        long entryBytes = 0;
        int read;
        while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
        {
            entryBytes += read;
            totalBytesRead += read;
            if (entryBytes > MaxEntryBytes || totalBytesRead > MaxTotalBytes)
            {
                throw new InvalidDataException("Package entry exceeds the allowed size limit.");
            }
            output.Write(buffer, 0, read);
        }
        return output.ToArray();
    }

    private static byte[]? TryExtractEmbeddedPdb(byte[]? data, ref long totalBytesRead)
    {
        if (data == null || data.Length < 8)
        {
            return data;
        }

        // Embedded portable PDB data starts with an "MPDB" signature and the
        // uncompressed size, followed by a raw Deflate stream of the PDB.
        if (data[0] != (byte)'M' || data[1] != (byte)'P' || data[2] != (byte)'D' || data[3] != (byte)'B')
        {
            return data;
        }

        int uncompressedSize = BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(4, 4));
        if (uncompressedSize < 0 || uncompressedSize > MaxEntryBytes)
        {
            throw new InvalidDataException("Embedded PDB exceeds the allowed size limit.");
        }

        try
        {
            using var input = new MemoryStream(data, 8, data.Length - 8, writable: false);
            using var deflate = new DeflateStream(input, CompressionMode.Decompress);
            using var output = new MemoryStream(uncompressedSize > 0 ? uncompressedSize : 0);
            byte[] buffer = new byte[81920];
            int read;
            while ((read = deflate.Read(buffer, 0, buffer.Length)) > 0)
            {
                totalBytesRead += read;
                if (output.Length + read > MaxEntryBytes || totalBytesRead > MaxTotalBytes)
                {
                    throw new InvalidDataException("Embedded PDB exceeds the allowed size limit.");
                }
                output.Write(buffer, 0, read);
            }
            return output.ToArray();
        }
        catch (InvalidDataException)
        {
            return null;
        }
    }

    private static bool PdbMatchesCodeView(byte[] pdbBytes, List<DebugDirectoryEntry> codeViewEntries)
    {
        if (codeViewEntries.Count == 0)
        {
            return false;
        }

        try
        {
            using var stream = new MemoryStream(pdbBytes, writable: false);
            using var provider = MetadataReaderProvider.FromPortablePdbStream(stream);
            var reader = provider.GetMetadataReader();
            var header = reader.DebugMetadataHeader;
            if (header == null)
            {
                return false;
            }

            byte[] id = header.Id.ToArray();
            if (id.Length < 20)
            {
                return false;
            }

            var pdbGuid = new Guid(id.AsSpan(0, 16));
            uint pdbStamp = BinaryPrimitives.ReadUInt32LittleEndian(id.AsSpan(16, 4));
            foreach (var entry in codeViewEntries)
            {
                if (!PeReader.TryReadCodeView(entry.Data, out var codeViewGuid, out uint codeViewAge) ||
                    codeViewGuid != pdbGuid)
                {
                    continue;
                }

                // Portable PDBs written by the .NET compilers store the stamp in the PDB id
                // while the CodeView entry uses age 1; Windows-style entries carry the stamp as age.
                if (codeViewAge == pdbStamp || codeViewAge == 1)
                {
                    return true;
                }
            }
            return false;
        }
        catch (Exception)
        {
            return false;
        }
    }

    private static bool ContainsSourceLink(byte[] pdbBytes)
    {
        // SourceLink custom debug info GUID: CC110556-A091-4D38-9FEC-25AB9A351A6A
        var guid = new Guid("CC110556-A091-4D38-9FEC-25AB9A351A6A");
        var pattern = guid.ToByteArray();
        for (int i = 0; i <= pdbBytes.Length - pattern.Length; i++)
        {
            bool match = true;
            for (int j = 0; j < pattern.Length; j++)
            {
                if (pdbBytes[i + j] != pattern[j])
                {
                    match = false;
                    break;
                }
            }
            if (match)
            {
                return true;
            }
        }
        return false;
    }
}
