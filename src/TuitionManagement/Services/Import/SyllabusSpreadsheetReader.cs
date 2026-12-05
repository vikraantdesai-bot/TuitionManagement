using System.Globalization;
using System.Text;
using ExcelDataReader;
using TuitionManagement.Models;

namespace TuitionManagement.Services.Import;

/// <summary>
/// Reads chapters and topics from .xlsx/.xls/.csv files. A two-column sheet is read as
/// chapter | topic (column order is detected from the header row); a single-column sheet is
/// parsed with the same outline rules as PDF/OCR text.
/// </summary>
public static class SyllabusSpreadsheetReader
{
    public static List<SyllabusImportChapter> Read(string path, string extension)
    {
        var rows = extension is ".csv" ? ReadCsv(path) : ReadWorkbook(path);
        if (rows.Count == 0) return new List<SyllabusImportChapter>();

        var swapColumns = rows.Any(row => LooksLikeTopicHeader(Get(row, 0)) && LooksLikeChapterHeader(Get(row, 1)));

        // Any data in the second column means the sheet is chapter | topic, even when the
        // chapter cell is only filled on the first row of each chapter.
        var hasSecondColumn = rows.Any(row => Get(row, 1) is not null);
        if (!hasSecondColumn)
            return SyllabusOutlineParser.Parse(string.Join('\n', rows.Select(row => row.FirstOrDefault(cell => cell is not null) ?? string.Empty)));

        var chapters = new List<SyllabusImportChapter>();
        SyllabusImportChapter? current = null;
        foreach (var row in rows)
        {
            var chapterCell = Get(row, swapColumns ? 1 : 0);
            var topicCell = Get(row, swapColumns ? 0 : 1);
            if (IsHeaderRow(chapterCell, topicCell)) continue;

            if (chapterCell is not null)
            {
                var lines = SplitCellLines(chapterCell)
                    .Select(SyllabusOutlineParser.DisplayChapterName)
                    .Where(line => line.Length > 0)
                    .ToList();

                if (lines.Count > 0 && (current is null ||
                    SyllabusOutlineParser.NormalizeName(lines[0]) != SyllabusOutlineParser.NormalizeName(current.Name)))
                {
                    current = chapters.FirstOrDefault(chapter =>
                        SyllabusOutlineParser.NormalizeName(chapter.Name) == SyllabusOutlineParser.NormalizeName(lines[0]));
                    if (current is null)
                    {
                        current = new SyllabusImportChapter { Name = lines[0] };
                        chapters.Add(current);
                    }
                }

                // Extra lines inside the chapter cell are topics of that chapter.
                if (current is not null)
                    foreach (var line in lines.Skip(1)) AddTopic(current, line);
            }

            if (topicCell is not null)
            {
                if (current is null)
                {
                    current = new SyllabusImportChapter { Name = "General" };
                    chapters.Add(current);
                }
                foreach (var line in SplitCellLines(topicCell)) AddTopic(current, line);
            }
        }

        return chapters.Where(chapter => chapter.Name.Length > 0).ToList();
    }

    private static void AddTopic(SyllabusImportChapter chapter, string line)
    {
        var name = SyllabusOutlineParser.CleanName(line);
        if (name.Length == 0) return;
        if (chapter.Topics.Any(topic => SyllabusOutlineParser.NormalizeName(topic) == SyllabusOutlineParser.NormalizeName(name))) return;
        chapter.Topics.Add(name);
    }

    private static string? Get(string?[] row, int index) => index < row.Length ? row[index] : null;

    private static IEnumerable<string> SplitCellLines(string cell) =>
        cell.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');

    private static bool IsHeaderRow(string? chapterCell, string? topicCell) =>
        LooksLikeChapterHeader(chapterCell) && LooksLikeTopicHeader(topicCell) ||
        LooksLikeChapterHeader(topicCell) && LooksLikeTopicHeader(chapterCell);

    private static bool LooksLikeChapterHeader(string? value) =>
        value is not null && value.Contains("chapter", StringComparison.OrdinalIgnoreCase);

    private static bool LooksLikeTopicHeader(string? value) =>
        value is not null && value.Contains("topic", StringComparison.OrdinalIgnoreCase);

    private static List<string?[]> ReadWorkbook(string path)
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        using var stream = File.OpenRead(path);
        using var reader = ExcelReaderFactory.CreateReader(stream);

        var rows = new List<string?[]>();
        do
        {
            while (reader.Read())
            {
                var cells = new string?[reader.FieldCount];
                for (var i = 0; i < reader.FieldCount; i++) cells[i] = CellText(reader.GetValue(i));
                if (cells.Any(cell => cell is not null)) rows.Add(cells);
            }
        } while (reader.NextResult());

        return rows;
    }

    private static string? CellText(object? value)
    {
        var text = value switch
        {
            null => null,
            DateTime date => date.ToString("d", CultureInfo.InvariantCulture),
            double number => number.ToString("0.############", CultureInfo.InvariantCulture),
            float number => number.ToString("0.############", CultureInfo.InvariantCulture),
            _ => Convert.ToString(value, CultureInfo.InvariantCulture),
        };
        return string.IsNullOrWhiteSpace(text) ? null : text.Trim();
    }

    private static List<string?[]> ReadCsv(string path)
    {
        var text = File.ReadAllText(path);
        var rows = new List<string?[]>();
        var record = new List<string?>();
        var field = new StringBuilder();
        var inQuotes = false;

        for (var i = 0; i < text.Length; i++)
        {
            var ch = text[i];
            if (inQuotes)
            {
                if (ch == '"')
                {
                    if (i + 1 < text.Length && text[i + 1] == '"') { field.Append('"'); i++; }
                    else inQuotes = false;
                }
                else field.Append(ch);
                continue;
            }

            switch (ch)
            {
                case '"': inQuotes = true; break;
                case ',': record.Add(EmptyToNull(field.ToString())); field.Clear(); break;
                case '\r': break;
                case '\n':
                    record.Add(EmptyToNull(field.ToString()));
                    field.Clear();
                    if (record.Any(value => value is not null)) rows.Add(record.ToArray());
                    record.Clear();
                    break;
                default: field.Append(ch); break;
            }
        }

        if (field.Length > 0 || record.Count > 0)
        {
            record.Add(EmptyToNull(field.ToString()));
            if (record.Any(value => value is not null)) rows.Add(record.ToArray());
        }

        return rows;
    }

    private static string? EmptyToNull(string value)
    {
        var text = value.Trim();
        return text.Length == 0 ? null : text;
    }
}
