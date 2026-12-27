using System.Buffers.Binary;

namespace Trysac.NugetPackageValidator;

/// <summary>Minimal PE/COFF reader to extract debug directory entries.</summary>
internal static class PeReader
{
    /// <summary>Reads debug directory entries from a PE image.</summary>
    /// <param name="image">Bytes of the PE file.</param>
    /// <returns>List of entries with their type and optional data.</returns>
    public static IReadOnlyList<DebugDirectoryEntry> ReadDebugEntries(byte[] image)
    {
        var result = new List<DebugDirectoryEntry>();
        try
        {
            if (image == null || image.Length < 0x40)
            {
                return result;
            }

            using var ms = new MemoryStream(image, writable: false);
            using var br = new BinaryReader(ms);

            // DOS header
            if (br.ReadUInt16() != 0x5A4D)
            {
                return result;
            }

            ms.Position = 0x3C;
            uint peOffset = br.ReadUInt32();
            if (peOffset > (uint)image.Length - 4)
            {
                return result;
            }

            ms.Position = peOffset;
            if (br.ReadUInt32() != 0x00004550)
            {
                return result;
            }

            // COFF header
            br.ReadUInt16(); // Machine
            ushort sectionCount = br.ReadUInt16();
            br.ReadUInt32(); // TimeDateStamp
            br.ReadUInt32(); // PointerToSymbolTable
            br.ReadUInt32(); // NumberOfSymbols
            ushort optHeaderSize = br.ReadUInt16();
            br.ReadUInt16(); // Characteristics

            // Optional header
            long optStart = ms.Position;
            ushort magic = br.ReadUInt16();
            if (magic != 0x10b && magic != 0x20b)
            {
                return result;
            }

            // Jump to NumberOfRvaAndSizes
            int offsetToNumRva = magic == 0x10b ? 92 : 108;
            if (optStart + offsetToNumRva + 4 > image.Length)
            {
                return result;
            }

            ms.Position = optStart + offsetToNumRva;
            uint numRvaAndSizes = br.ReadUInt32();

            // Data directories start after NumberOfRvaAndSizes
            long dataDirStart = ms.Position;
            const int debugDirectoryIndex = 6;
            if (numRvaAndSizes <= debugDirectoryIndex)
            {
                return result;
            }

            // Read debug directory RVA and size
            ms.Position = dataDirStart + debugDirectoryIndex * 8;
            uint debugDirRva = br.ReadUInt32();
            uint debugDirSize = br.ReadUInt32();
            if (debugDirRva == 0 || debugDirSize == 0)
            {
                return result;
            }

            // Map RVA to file offset using section headers
            uint debugDirOffset = RvaToFileOffset(br, optStart, optHeaderSize, sectionCount, debugDirRva, image.Length);
            if (debugDirOffset == 0)
            {
                return result;
            }

            // Parse debug directory entries
            long debugDirPos = debugDirOffset;
            long debugDirEnd = (long)debugDirOffset + debugDirSize;
            while (debugDirPos + 28 <= debugDirEnd)
            {
                ms.Position = debugDirPos;
                // Characteristics (4), TimeDateStamp (4), MajorVersion(2), MinorVersion(2), Type(4), SizeOfData(4), AddressOfRawData(4), PointerToRawData(4)
                ms.Position += 12; // skip to Type
                int type = br.ReadInt32();
                int sizeOfData = br.ReadInt32();
                br.ReadInt32(); // AddressOfRawData (RVA, not a file offset)
                int pointerToRawData = br.ReadInt32();

                byte[]? data = null;
                if (sizeOfData > 0 && pointerToRawData > 0 && (long)pointerToRawData + sizeOfData <= image.Length)
                {
                    ms.Position = pointerToRawData;
                    data = br.ReadBytes(sizeOfData);
                }
                result.Add(new DebugDirectoryEntry(type, data));
                debugDirPos += 28;
            }
        }
        catch (Exception)
        {
            // ignore malformed PE, return what we have so far
        }
        return result;
    }

    /// <summary>Returns true when the image is a managed assembly (has a CLI header).</summary>
    /// <param name="image">Bytes of the PE file.</param>
    /// <returns>True when the PE has a non-empty COM descriptor data directory.</returns>
    public static bool IsManagedAssembly(byte[] image)
    {
        try
        {
            if (image == null || image.Length < 0x40)
            {
                return false;
            }

            using var ms = new MemoryStream(image, writable: false);
            using var br = new BinaryReader(ms);

            if (br.ReadUInt16() != 0x5A4D)
            {
                return false;
            }

            ms.Position = 0x3C;
            uint peOffset = br.ReadUInt32();
            if (peOffset > (uint)image.Length - 4)
            {
                return false;
            }

            ms.Position = peOffset;
            if (br.ReadUInt32() != 0x00004550)
            {
                return false;
            }

            br.ReadUInt16(); // Machine
            br.ReadUInt16(); // NumberOfSections
            br.ReadUInt32(); // TimeDateStamp
            br.ReadUInt32(); // PointerToSymbolTable
            br.ReadUInt32(); // NumberOfSymbols
            br.ReadUInt16(); // SizeOfOptionalHeader
            br.ReadUInt16(); // Characteristics

            long optStart = ms.Position;
            ushort magic = br.ReadUInt16();
            int offsetToNumRva = magic switch
            {
                0x10b => 92,
                0x20b => 108,
                _ => -1,
            };
            if (offsetToNumRva < 0 || optStart + offsetToNumRva + 4 > image.Length)
            {
                return false;
            }

            ms.Position = optStart + offsetToNumRva;
            uint numRvaAndSizes = br.ReadUInt32();
            const int comDescriptorIndex = 14;
            if (numRvaAndSizes <= comDescriptorIndex)
            {
                return false;
            }

            long dirPos = ms.Position + (long)comDescriptorIndex * 8;
            if (dirPos + 8 > image.Length)
            {
                return false;
            }

            ms.Position = dirPos;
            uint rva = br.ReadUInt32();
            uint size = br.ReadUInt32();
            return rva != 0 && size != 0;
        }
        catch (Exception)
        {
            return false;
        }
    }

    /// <summary>Reads a CodeView debug directory entry payload ("RSDS" + GUID + age).</summary>
    /// <param name="data">Raw entry data.</param>
    /// <param name="guid">The GUID of the PDB.</param>
    /// <param name="age">The stamp/age of the PDB.</param>
    /// <returns>True when the data is a valid RSDS CodeView payload.</returns>
    public static bool TryReadCodeView(byte[]? data, out Guid guid, out uint age)
    {
        guid = Guid.Empty;
        age = 0;
        if (data == null || data.Length < 24)
        {
            return false;
        }

        if (data[0] != (byte)'R' || data[1] != (byte)'S' || data[2] != (byte)'D' || data[3] != (byte)'S')
        {
            return false;
        }

        guid = new Guid(data.AsSpan(4, 16));
        age = BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(20, 4));
        return true;
    }

    private static uint RvaToFileOffset(BinaryReader br, long optStart, ushort optHeaderSize, ushort sectionCount, uint rva, long imageLength)
    {
        long sectionStart = optStart + optHeaderSize;
        br.BaseStream.Position = sectionStart;
        for (int i = 0; i < sectionCount; i++)
        {
            br.ReadBytes(8); // Name
            uint virtualSize = br.ReadUInt32();
            uint virtualAddress = br.ReadUInt32();
            uint sizeOfRawData = br.ReadUInt32();
            uint pointerToRawData = br.ReadUInt32();
            br.ReadUInt32(); // PointerToRelocations
            br.ReadUInt32(); // PointerToLinenumbers
            br.ReadUInt16(); // NumberOfRelocations
            br.ReadUInt16(); // NumberOfLinenumbers
            br.ReadUInt32(); // Characteristics

            long sectionSize = Math.Max(virtualSize, sizeOfRawData);
            long sectionEnd = (long)virtualAddress + sectionSize;
            if (rva >= virtualAddress && rva < sectionEnd)
            {
                long fileOffset = (long)pointerToRawData + (rva - virtualAddress);
                if (fileOffset >= 0 && fileOffset < imageLength)
                {
                    return (uint)fileOffset;
                }
                return 0;
            }
        }
        return 0;
    }
}

/// <summary>Debug directory entry.</summary>
internal readonly record struct DebugDirectoryEntry(int Type, byte[]? Data);
