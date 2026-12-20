using System.Globalization;
using System.Text.RegularExpressions;
using ClosedXML.Excel;

namespace StajEvrak.Api.Ek17;

// Resmi Ek-17 Excel şablonunu salt okunur olarak açıp bellek içinde (MemoryStream) dolduran üretici.
public class Ek17ExcelGenerator : Ek17DocumentGeneratorBase
{
    public const string ExcelContentType =
        "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    private const int FirstDataRow = 6;
    private const string DepartmentCell = "B2";
    private const string AcademicYearCell = "B3";
    private const string DateFooterCell = "C27";

    private static readonly Regex AcademicYearPlaceholderRegex =
        new(@"^[….]+-[….]+", RegexOptions.Compiled);

    private readonly string _templatePath;

    public Ek17ExcelGenerator() : this(null, null) { }

    internal Ek17ExcelGenerator(string? templatePath, Func<DateOnly>? todayProvider = null)
        : base(todayProvider)
    {
        _templatePath = templatePath
            ?? Path.Combine(AppContext.BaseDirectory, "Ek17", "Templates", "ek17_sablon.xlsx");
    }

    public override string ContentType => ExcelContentType;
    public override string FileName => "Ek-17.xlsx";

    protected override byte[] Render(IReadOnlyList<Ek17Row> rows)
    {
        if (!File.Exists(_templatePath))
            throw new FileNotFoundException($"Ek-17 şablon dosyası bulunamadı: {_templatePath}", _templatePath);

        // Şablon dosyası salt okunur açılır; diskteki kopya asla değiştirilmez.
        using var templateStream = File.OpenRead(_templatePath);
        using var workbook = new XLWorkbook(templateStream);

        // Sayfa adına güvenmeden ilk çalışma sayfası kullanılır.
        var worksheet = workbook.Worksheets.First();

        if (rows.Count > 0)
        {
            WriteHeader(worksheet, rows[0].Department, rows[0].AcademicYear);
            WriteRows(worksheet, rows);
        }

        WriteFooterDate(worksheet);

        using var output = new MemoryStream();
        workbook.SaveAs(output);
        return output.ToArray();
    }

    private static void WriteHeader(IXLWorksheet worksheet, string department, string academicYear)
    {
        if (!string.IsNullOrWhiteSpace(department))
            worksheet.Cell(DepartmentCell).Value = FormatDepartmentHeader(department);

        if (!string.IsNullOrWhiteSpace(academicYear))
        {
            var cell = worksheet.Cell(AcademicYearCell);
            var existing = cell.GetString();

            cell.Value = AcademicYearPlaceholderRegex.IsMatch(existing)
                ? AcademicYearPlaceholderRegex.Replace(existing, academicYear.Trim()).TrimEnd()
                : $"{academicYear.Trim()}   EĞİTİM ÖĞRETİM DÖNEMİ STAJ BAŞVURU LİSTESİ";
        }
    }

    private static void WriteRows(IXLWorksheet worksheet, IReadOnlyList<Ek17Row> rows)
    {
        for (var i = 0; i < rows.Count; i++)
        {
            var rowIndex = FirstDataRow + i;
            var row = rows[i];

            // B sütunu (Sıra No 1-17) şablonda zaten doludur; dokunulmaz.
            WriteText(worksheet.Cell(rowIndex, "C"), row.FirstName);
            WriteText(worksheet.Cell(rowIndex, "D"), row.LastName);
            WriteText(worksheet.Cell(rowIndex, "E"), row.TcNoCellValue, forceTextFormat: true, wrapText: true);
            WriteText(worksheet.Cell(rowIndex, "F"), row.BirthDate, forceTextFormat: true);
            WriteIntegerOrText(worksheet.Cell(rowIndex, "G"), row.HealthStatusCode);
            WriteText(worksheet.Cell(rowIndex, "H"), row.InternshipStartDate, forceTextFormat: true);
            WriteText(worksheet.Cell(rowIndex, "I"), row.InternshipEndDate, forceTextFormat: true);
            WriteIntegerOrText(worksheet.Cell(rowIndex, "J"), row.InternshipDays);
            // K sütunu (Devam Etmediği Günler) bilerek boş bırakılır.
            WriteText(worksheet.Cell(rowIndex, "L"), row.IsAbroad);
            WriteText(
                worksheet.Cell(rowIndex, "M"),
                row.WorkplaceNameAndAddress,
                wrapText: true,
                disableShrinkToFit: true);
        }
    }

    private void WriteFooterDate(IXLWorksheet worksheet)
    {
        var cell = worksheet.Cell(DateFooterCell);
        var label = cell.GetString().TrimEnd();
        if (string.IsNullOrWhiteSpace(label))
            label = "Tarih :";

        cell.Value = $"{label} {FormatToday()}";
    }

    private static void WriteText(
        IXLCell cell,
        string value,
        bool forceTextFormat = false,
        bool wrapText = false,
        bool disableShrinkToFit = false)
    {
        if (wrapText)
            cell.Style.Alignment.WrapText = true;

        if (disableShrinkToFit)
            cell.Style.Alignment.ShrinkToFit = false;

        if (string.IsNullOrEmpty(value))
            return;

        if (forceTextFormat)
            cell.Style.NumberFormat.Format = "@";

        cell.Value = value;
    }

    // Şablonda G sütunu tarih biçimi taşıyabildiği için sayısal değerde açıkça tam sayı biçimi atanır.
    private static void WriteIntegerOrText(IXLCell cell, string value)
    {
        if (string.IsNullOrEmpty(value))
            return;

        if (int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var number))
        {
            cell.Style.NumberFormat.Format = "0";
            cell.Value = number;
            return;
        }

        cell.Style.NumberFormat.Format = "@";
        cell.Value = value;
    }
}
