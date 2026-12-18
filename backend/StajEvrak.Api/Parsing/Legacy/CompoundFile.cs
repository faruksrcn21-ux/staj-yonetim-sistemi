using System.Buffers.Binary;
using System.Text;

namespace StajEvrak.Api.Parsing.Legacy;

// Eski Office dosyaları (.doc, .xls) bir "bileşik dosya"dır (Compound File Binary, MS-CFB):
// dosyanın içinde küçük bir dosya sistemi vardır. Bu sınıf ondan adıyla bir akış (stream) okur.
// Yapı: 512 baytlık başlık, sektörler, sektör zincirlerini tutan FAT tablosu, akışların listesi
// (dizin) ve küçük akışlar için 64 baytlık mini sektörler.
public sealed class CompoundFile
{
    private static readonly byte[] Signature = { 0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1 };
    private const uint EndOfChain = 0xFFFFFFFE;
    private const uint NoStream = 0xFFFFFFFF;
    private const int DirectoryEntrySize = 128;

    private readonly byte[] _file;
    private readonly int _sectorSize;
    private readonly int _miniSectorSize;
    private readonly uint _miniStreamCutoff;
    private readonly uint[] _fat;
    private readonly uint[] _miniFat;
    private readonly List<(string Name, int Type, uint Start, long Size)> _entries;
    private readonly byte[] _miniStream;

    public CompoundFile(byte[] file)
    {
        if (file.Length < 512 || !file.AsSpan(0, 8).SequenceEqual(Signature))
            throw new InvalidDataException("Dosya eski Office biçiminde değil.");

        _file = file;
        _sectorSize = 1 << U16(0x1E);
        _miniSectorSize = 1 << U16(0x20);
        _miniStreamCutoff = U32(0x38);

        _fat = ReadFat();
        _entries = ReadDirectory(ReadChain(U32(0x30)));
        _miniFat = ToUInts(ReadChain(U32(0x3C)));

        var root = _entries.FirstOrDefault(e => e.Type == 5);
        _miniStream = root.Name is null ? Array.Empty<byte>() : Truncate(ReadChain(root.Start), root.Size);
    }

    public static CompoundFile Open(string path) => new(File.ReadAllBytes(path));

    public bool HasStream(string name) => _entries.Any(e => e.Type == 2 && e.Name == name);

    public byte[] ReadStream(string name)
    {
        var entry = _entries.FirstOrDefault(e => e.Type == 2 && e.Name == name);
        if (entry.Name is null)
            throw new InvalidDataException($"Belgede '{name}' akışı yok.");

        // Küçük akışlar mini sektörlerde durur.
        var data = entry.Size < _miniStreamCutoff ? ReadMiniChain(entry.Start) : ReadChain(entry.Start);
        return Truncate(data, entry.Size);
    }

    private uint[] ReadFat()
    {
        var fatSectorCount = U32(0x2C);
        var fatSectors = new List<uint>();

        // FAT sektörlerinin ilk 109'u başlıkta, kalanı DIFAT sektörlerinde listelenir.
        for (var i = 0; i < 109 && fatSectors.Count < fatSectorCount; i++)
            fatSectors.Add(U32(0x4C + i * 4));

        var difat = U32(0x44);
        var perSector = _sectorSize / 4 - 1;
        for (var guard = 0; difat != EndOfChain && difat != NoStream && fatSectors.Count < fatSectorCount; guard++)
        {
            if (guard > SectorCount)
                throw new InvalidDataException("DIFAT zinciri bozuk.");
            var offset = SectorOffset(difat);
            for (var i = 0; i < perSector && fatSectors.Count < fatSectorCount; i++)
                fatSectors.Add(U32(offset + i * 4));
            difat = U32(offset + perSector * 4);
        }

        var fat = new List<uint>();
        foreach (var sector in fatSectors)
        {
            var offset = SectorOffset(sector);
            for (var i = 0; i < _sectorSize / 4 && offset + i * 4 + 4 <= _file.Length; i++)
                fat.Add(U32(offset + i * 4));
        }
        return fat.ToArray();
    }

    private static List<(string, int, uint, long)> ReadDirectory(byte[] directory)
    {
        var entries = new List<(string, int, uint, long)>();
        for (var offset = 0; offset + DirectoryEntrySize <= directory.Length; offset += DirectoryEntrySize)
        {
            var entry = directory.AsSpan(offset, DirectoryEntrySize);
            int nameLength = BinaryPrimitives.ReadUInt16LittleEndian(entry[64..]);
            var name = nameLength >= 2 ? Encoding.Unicode.GetString(entry[..Math.Min(64, nameLength - 2)]) : "";
            var type = entry[66];
            var start = BinaryPrimitives.ReadUInt32LittleEndian(entry[116..]);
            // 512 baytlık sektörlü (sürüm 3) dosyalarda boyutun sadece alt 32 biti geçerlidir.
            long size = BinaryPrimitives.ReadUInt32LittleEndian(entry[120..]);
            entries.Add((name, type, start, size));
        }
        return entries;
    }

    private byte[] ReadChain(uint start)
    {
        using var output = new MemoryStream();
        for (var (sector, guard) = (start, 0); sector != EndOfChain && sector != NoStream; guard++)
        {
            if (sector >= _fat.Length && _fat.Length > 0 || guard > SectorCount)
                throw new InvalidDataException("Sektör zinciri bozuk.");
            var offset = SectorOffset(sector);
            output.Write(_file, offset, Math.Min(_sectorSize, _file.Length - offset));
            if (_fat.Length == 0)
                break;
            sector = _fat[sector];
        }
        return output.ToArray();
    }

    private byte[] ReadMiniChain(uint start)
    {
        using var output = new MemoryStream();
        for (var (sector, guard) = (start, 0); sector != EndOfChain && sector != NoStream; guard++)
        {
            var offset = (long)sector * _miniSectorSize;
            if (sector >= _miniFat.Length || offset >= _miniStream.Length || guard > _miniFat.Length)
                throw new InvalidDataException("Mini sektör zinciri bozuk.");
            output.Write(_miniStream, (int)offset, (int)Math.Min(_miniSectorSize, _miniStream.Length - offset));
            sector = _miniFat[sector];
        }
        return output.ToArray();
    }

    private int SectorCount => _file.Length / _sectorSize;

    private int SectorOffset(uint sector)
    {
        var offset = ((long)sector + 1) * _sectorSize;
        if (offset >= _file.Length)
            throw new InvalidDataException("Sektör dosyanın dışında.");
        return (int)offset;
    }

    private static byte[] Truncate(byte[] data, long size) =>
        size < data.Length ? data[..(int)size] : data;

    private static uint[] ToUInts(byte[] data)
    {
        var result = new uint[data.Length / 4];
        for (var i = 0; i < result.Length; i++)
            result[i] = BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(i * 4));
        return result;
    }

    private ushort U16(int offset) => BinaryPrimitives.ReadUInt16LittleEndian(_file.AsSpan(offset));
    private uint U32(int offset) => BinaryPrimitives.ReadUInt32LittleEndian(_file.AsSpan(offset));
}
