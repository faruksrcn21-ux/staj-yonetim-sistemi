using System.Buffers.Binary;
using System.Text;

namespace StajEvrak.Api.Parsing.Legacy;

// Word 97-2003 (.doc) paragrafı. RowEnd: tablo satırının sonu (hücre değil).
// CellEdges: satır sonunda hücrelerin sol/sağ kenarları (twip, 1/20 punto).
public sealed record WordParagraph(string Text, bool InTable, bool CellEnd, bool RowEnd, IReadOnlyList<short> CellEdges);

// .doc'un ana metnini paragraf paragraf okur (MS-DOC).
//  - FIB (dosyanın başı): metnin uzunluğu ve tabloların yerleri.
//  - Parça tablosu (CLX): metin dosyada parça parça, her parça 8 bitlik ya da UTF-16 olabilir.
//  - PAPX (paragraf özellikleri): paragraf tabloda mı, satır sonu mu (TTP), hücre kenarları.
// Tablo hücresinin sonu da satırın sonu da aynı 0x07 karakteriyle yazılır; aradaki farkı sadece
// paragraf özelliği söyler. Boş bir hücre de "\x07" olduğu için bu ayrım tahminle yapılamaz.
public sealed class WordBinaryText
{
    private const ushort WordIdent = 0xA5EC;
    private const ushort MinimumFibVersion = 0x00C1;   // Word 97; daha eskileri farklı bir biçimdir

    private const ushort SprmPFInTable = 0x2416;
    private const ushort SprmPFTtp = 0x2417;
    private const ushort SprmPHugePapx = 0x6646;
    private const ushort SprmTDefTable = 0xD608;
    private const ushort SprmPChgTabs = 0xC615;

    private readonly byte[] _word;
    private readonly byte[] _table;
    private readonly byte[]? _data;
    private readonly List<(uint FirstFc, uint LastFc, int Page)> _papxPages = new();
    private readonly Dictionary<int, byte[]> _fkpCache = new();

    private WordBinaryText(byte[] word, byte[] table, byte[]? data)
    {
        _word = word;
        _table = table;
        _data = data;
    }

    public static IReadOnlyList<WordParagraph> Read(CompoundFile file)
    {
        var word = file.ReadStream("WordDocument");
        if (word.Length < 0x200 || U16(word, 0) != WordIdent)
            throw new InvalidDataException("Word belgesi değil.");
        if (U16(word, 2) < MinimumFibVersion)
            throw new NotSupportedException("Word 6/95 biçimindeki .doc desteklenmiyor.");

        var flags = U16(word, 0x0A);
        if ((flags & 0x0100) != 0)
            throw new NotSupportedException("Belge parola ile korunuyor.");

        var tableName = (flags & 0x0200) != 0 ? "1Table" : "0Table";
        var data = file.HasStream("Data") ? file.ReadStream("Data") : null;
        var reader = new WordBinaryText(word, file.ReadStream(tableName), data);
        return reader.ReadParagraphs();
    }

    private IReadOnlyList<WordParagraph> ReadParagraphs()
    {
        // FibRgLw97 0x40'tan başlar; ccpText (ana metnin karakter sayısı) dördüncü alandır.
        var mainTextLength = I32(_word, 0x4C);
        var (clxFc, clxSize) = (U32(_word, 0x1A2), U32(_word, 0x1A6));
        var (papxFc, papxSize) = (U32(_word, 0x102), U32(_word, 0x106));
        ReadPapxPages(papxFc, papxSize);

        var paragraphs = new List<WordParagraph>();
        var text = new StringBuilder();
        var fields = new Stack<bool>();   // her açık alan için: hâlâ alan kodunda mıyız?

        foreach (var (ch, fc) in Characters(clxFc, clxSize, mainTextLength))
        {
            switch (ch)
            {
                case '\u0013': fields.Push(true); continue;                      // alan başı: kod gelir
                case '\u0014': if (fields.Count > 0) { fields.Pop(); fields.Push(false); } continue; // sonuç gelir
                case '\u0015': if (fields.Count > 0) fields.Pop(); continue;     // alan sonu
            }
            if (fields.Contains(true))
                continue;   // "PAGE", "FORMTEXT" gibi alan kodları metne girmez

            switch (ch)
            {
                case '\r':
                case '\u0007':
                case '\u000C':
                    paragraphs.Add(EndParagraph(text.ToString(), fc, ch == '\u0007'));
                    text.Clear();
                    break;
                case '\u000B':
                case '\t':
                case '\u00A0':
                    text.Append(' ');
                    break;
                case '\u001E':
                    text.Append('-');   // bölünmez tire
                    break;
                case < ' ':
                    break;              // resim, dipnot işareti, isteğe bağlı tire (0x1F) vb.
                default:
                    text.Append(ch);
                    break;
            }
        }
        if (text.Length > 0)
            paragraphs.Add(new WordParagraph(text.ToString(), false, false, false, Array.Empty<short>()));
        return paragraphs;
    }

    private WordParagraph EndParagraph(string text, uint markFc, bool cellMark)
    {
        var (inTable, rowEnd, edges) = ParagraphProperties(markFc);
        return new WordParagraph(text, inTable || cellMark, cellMark && !rowEnd, cellMark && rowEnd, edges);
    }

    // ------------------------------------------------------------ metin (parça tablosu)

    private IEnumerable<(char Ch, uint Fc)> Characters(uint clxFc, uint clxSize, int mainTextLength)
    {
        var clx = _table.AsSpan((int)clxFc, (int)clxSize).ToArray();
        var pos = 0;
        while (pos < clx.Length && clx[pos] == 0x01)          // Prc: parça biçim değişiklikleri, atlanır
            pos += 3 + U16(clx, pos + 1);
        if (pos >= clx.Length || clx[pos] != 0x02)
            throw new InvalidDataException("Parça tablosu bulunamadı.");

        var plcSize = I32(clx, pos + 1);
        var plc = pos + 5;
        var pieceCount = (plcSize - 4) / 12;                  // (n+1) CP + n x 8 baytlık PCD

        for (var i = 0; i < pieceCount; i++)
        {
            var cpStart = I32(clx, plc + i * 4);
            var cpEnd = Math.Min(I32(clx, plc + (i + 1) * 4), mainTextLength);
            if (cpStart >= mainTextLength)
                yield break;

            var rawFc = U32(clx, plc + (pieceCount + 1) * 4 + i * 8 + 2);
            var compressed = (rawFc & 0x40000000) != 0;
            var fc = rawFc & 0x3FFFFFFF;

            for (var cp = cpStart; cp < cpEnd; cp++)
            {
                if (compressed)
                {
                    var at = fc / 2 + (uint)(cp - cpStart);
                    yield return (Compressed(_word[at]), at);
                }
                else
                {
                    var at = fc + (uint)(cp - cpStart) * 2;
                    yield return ((char)U16(_word, (int)at), at);
                }
            }
        }
    }

    // 8 bitlik parçalar Windows-1252'dir; 0x80-0x9F arası ASCII dışı karakterlere karşılık gelir.
    private static char Compressed(byte b) => b switch
    {
        0x82 => '\u201A', 0x83 => '\u0192', 0x84 => '\u201E', 0x85 => '\u2026', 0x86 => '\u2020',
        0x87 => '\u2021', 0x88 => '\u02C6', 0x89 => '\u2030', 0x8A => '\u0160', 0x8B => '\u2039',
        0x8C => '\u0152', 0x91 => '\u2018', 0x92 => '\u2019', 0x93 => '\u201C', 0x94 => '\u201D',
        0x95 => '\u2022', 0x96 => '\u2013', 0x97 => '\u2014', 0x98 => '\u02DC', 0x99 => '\u2122',
        0x9A => '\u0161', 0x9B => '\u203A', 0x9C => '\u0153', 0x9F => '\u0178',
        _ => (char)b,
    };

    // ------------------------------------------------------------ paragraf özellikleri (PAPX)

    private void ReadPapxPages(uint fc, uint size)
    {
        // PlcBtePapx: (n+1) dosya konumu ve her aralık için 4 baytlık FKP sayfa numarası.
        var count = ((int)size - 4) / 8;
        for (var i = 0; i < count; i++)
        {
            var first = U32(_table, (int)fc + i * 4);
            var last = U32(_table, (int)fc + (i + 1) * 4);
            var page = (int)(U32(_table, (int)fc + (count + 1) * 4 + i * 4) & 0x3FFFFF);
            _papxPages.Add((first, last, page));
        }
    }

    private (bool InTable, bool RowEnd, IReadOnlyList<short> Edges) ParagraphProperties(uint markFc) =>
        PropertiesFrom(FindPapx(markFc));

    private (bool InTable, bool RowEnd, IReadOnlyList<short> Edges) PropertiesFrom(byte[] grpprl)
    {
        bool inTable = false, rowEnd = false;
        IReadOnlyList<short> edges = Array.Empty<short>();
        foreach (var (sprm, operand) in Sprms(grpprl))
        {
            switch (sprm)
            {
                case SprmPFInTable: inTable = operand[0] != 0; break;
                case SprmPFTtp: rowEnd = operand[0] != 0; break;
                case SprmTDefTable: edges = CellEdges(operand); break;
                case SprmPHugePapx when _data is not null:
                    // Uzun özellikler (ör. çok hücreli satırlar) Data akışında durur.
                    var at = (int)BinaryPrimitives.ReadUInt32LittleEndian(operand);
                    var huge = PropertiesFrom(_data.AsSpan(at + 2, U16(_data, at)).ToArray());
                    inTable |= huge.InTable;
                    rowEnd |= huge.RowEnd;
                    if (huge.Edges.Count > 0) edges = huge.Edges;
                    break;
            }
        }
        return (inTable, rowEnd, edges);
    }

    // sprmTDefTable: hücre sayısı ve (sayı+1) adet kenar konumu.
    private static short[] CellEdges(byte[] operand)
    {
        if (operand.Length < 1)
            return Array.Empty<short>();
        var cells = operand[0];
        var edges = new short[Math.Min(cells + 1, (operand.Length - 1) / 2)];
        for (var i = 0; i < edges.Length; i++)
            edges[i] = BinaryPrimitives.ReadInt16LittleEndian(operand.AsSpan(1 + i * 2));
        return edges;
    }

    private byte[] FindPapx(uint fc)
    {
        foreach (var (first, last, page) in _papxPages)
        {
            if (fc < first || fc >= last)
                continue;

            var fkp = Fkp(page);
            int runs = fkp[511];
            for (var i = 0; i < runs; i++)
            {
                if (fc < U32(fkp, i * 4) || fc >= U32(fkp, (i + 1) * 4))
                    continue;
                var offset = fkp[(runs + 1) * 4 + i * 13] * 2;
                if (offset == 0)
                    return Array.Empty<byte>();      // varsayılan özellikler: tablo dışı
                int cb = fkp[offset];
                var (start, length) = cb == 0 ? (offset + 2, fkp[offset + 1] * 2) : (offset + 1, cb * 2 - 1);
                // İlk iki bayt paragraf stilidir (istd); sonrası sprm listesi.
                return length > 2 ? fkp.AsSpan(start + 2, Math.Min(length - 2, 511 - start - 2)).ToArray() : Array.Empty<byte>();
            }
        }
        return Array.Empty<byte>();
    }

    private byte[] Fkp(int page)
    {
        if (!_fkpCache.TryGetValue(page, out var fkp))
            _fkpCache[page] = fkp = _word.AsSpan(page * 512, 512).ToArray();
        return fkp;
    }

    // Sprm: 2 baytlık işlem kodu + işlenen. İşlenenin boyu kodun üst 3 bitinden (spra) gelir.
    private static IEnumerable<(ushort Sprm, byte[] Operand)> Sprms(byte[] grpprl)
    {
        var pos = 0;
        while (pos + 2 <= grpprl.Length)
        {
            var sprm = U16(grpprl, pos);
            pos += 2;
            int size;
            switch (sprm >> 13)
            {
                case 0: case 1: size = 1; break;
                case 2: case 4: case 5: size = 2; break;
                case 3: size = 4; break;
                case 7: size = 3; break;
                default:
                    if (pos >= grpprl.Length) yield break;
                    if (sprm == SprmTDefTable)
                    {
                        if (pos + 2 > grpprl.Length) yield break;
                        size = U16(grpprl, pos) - 1;
                        pos += 2;
                    }
                    else if (sprm == SprmPChgTabs && grpprl[pos] == 255 && pos + 1 < grpprl.Length)
                    {
                        // Uzun sekme listesi: silinen (2+2 bayt) ve eklenen (2+1 bayt) sekmeler.
                        var deleted = grpprl[pos + 1];
                        var addedAt = pos + 2 + deleted * 4;
                        var added = addedAt < grpprl.Length ? grpprl[addedAt] : 0;
                        size = 2 + deleted * 4 + added * 3;
                        pos += 1;
                    }
                    else
                    {
                        size = grpprl[pos];
                        pos += 1;
                    }
                    break;
            }
            if (size < 0 || pos + size > grpprl.Length)
                yield break;
            yield return (sprm, grpprl.AsSpan(pos, size).ToArray());
            pos += size;
        }
    }

    private static ushort U16(byte[] b, int offset) => BinaryPrimitives.ReadUInt16LittleEndian(b.AsSpan(offset));
    private static uint U32(byte[] b, int offset) => BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(offset));
    private static int I32(byte[] b, int offset) => BinaryPrimitives.ReadInt32LittleEndian(b.AsSpan(offset));
}
