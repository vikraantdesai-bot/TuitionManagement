namespace TuitionManagement.Helpers;

/// <summary>
/// A recognized word with its position on the page, in image pixels. <paramref name="Line"/> is the
/// OCR engine's own line number for the word (-1 when unknown).
/// </summary>
public readonly record struct OcrWordBox(string Text, double X, double Y, double Width, double Height, int Line = -1);

/// <summary>
/// Rebuilds readable text from OCR word boxes. Engines return words in scan order, which
/// scrambles two-column pages (contents/index pages), so words are grouped into rows and rows
/// are ordered column by column.
/// Within a row, a wide horizontal gap is written as a tab, so table columns (title | author |
/// page) stay apart for the syllabus parser.
/// </summary>
public static class OcrWordLayout
{
    /// <summary>Vertical band, as a share of the page width, that must be empty to count as a gutter.</summary>
    private const double MinGutterRatio = 0.025;

    /// <summary>A gap wider than this many word heights separates table columns.</summary>
    private const double ColumnGapHeights = 1.6;

    public static List<string> BuildLines(IReadOnlyList<OcrWordBox> words)
    {
        if (words.Count == 0) return new List<string>();

        var columns = SplitColumns(words);
        var lines = new List<string>();
        foreach (var column in columns) lines.AddRange(GroupLines(column));
        return lines;
    }

    public static string BuildText(IReadOnlyList<OcrWordBox> words) =>
        string.Join("\n", BuildLines(words));

    /// <summary>Mean word height; below roughly 11 px the text is not reliably readable.</summary>
    public static double AverageWordHeight(IReadOnlyList<OcrWordBox> words) =>
        words.Count == 0 ? 0 : words.Average(word => word.Height);

    private static List<List<OcrWordBox>> SplitColumns(IReadOnlyList<OcrWordBox> words)
    {
        var left = words.Min(word => word.X);
        var right = words.Max(word => word.X + word.Width);
        var width = right - left;
        if (width <= 0) return new List<List<OcrWordBox>> { words.ToList() };

        // Empty vertical bands: x positions no word crosses.
        var bands = new List<(double Start, double End)>();
        var spans = words
            .Select(word => (Start: word.X, End: word.X + word.Width))
            .OrderBy(span => span.Start)
            .ToList();

        var cursor = left;
        foreach (var span in spans)
        {
            if (span.Start - cursor >= width * MinGutterRatio) bands.Add((cursor, span.Start));
            cursor = Math.Max(cursor, span.End);
        }
        if (right - cursor >= width * MinGutterRatio) bands.Add((cursor, right));

        // Interior bands only; a band at either edge is just page margin.
        bands = bands
            .Where(band => band.Start > left + width * 0.1 && band.End < right - width * 0.1)
            .OrderByDescending(band => band.End - band.Start)
            .ToList();

        if (bands.Count == 0) return new List<List<OcrWordBox>> { words.ToList() };

        var gutter = bands[0];
        var middle = (gutter.Start + gutter.End) / 2;
        var first = words.Where(word => word.X + word.Width / 2 < middle).ToList();
        var second = words.Where(word => word.X + word.Width / 2 >= middle).ToList();

        // A real column needs enough content of its own; otherwise it was a table cell or margin.
        var firstLines = GroupLines(first);
        var secondLines = GroupLines(second);
        if (first.Count < 6 || second.Count < 6 || firstLines.Count < 3 || secondLines.Count < 3)
            return new List<List<OcrWordBox>> { words.ToList() };

        // A table, not two columns of text: titles on the left, page numbers (or author + page)
        // on the right. Splitting it would separate every title from its page number.
        if (EndsInNumberShare(secondLines) >= 0.6 && EndsInNumberShare(firstLines) < 0.3)
            return new List<List<OcrWordBox>> { words.ToList() };

        var columns = new List<List<OcrWordBox>> { first, second };
        // Each column may itself be two columns wide.
        var expanded = new List<List<OcrWordBox>>();
        foreach (var column in columns)
        {
            if (column.Count >= 12) expanded.AddRange(SplitColumns(column));
            else expanded.Add(column);
        }
        return expanded;
    }

    private static double EndsInNumberShare(List<string> lines) =>
        lines.Count == 0 ? 0 : lines.Count(line =>
        {
            var last = line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries).LastOrDefault() ?? string.Empty;
            return last.Length > 0 && last.All(char.IsDigit);
        }) / (double)lines.Count;

    /// <summary>
    /// Groups words into rows. The OCR engine's own lines follow the slant of a photographed page,
    /// so they are kept whole and joined left to right with any other line that continues on the
    /// same slant (a page number printed far to the right, say). Fixed horizontal bands would cut a
    /// tilted line in two.
    /// </summary>
    private static List<string> GroupLines(IReadOnlyList<OcrWordBox> words)
    {
        if (words.Count == 0) return new List<string>();

        var height = Math.Max(2, words.Select(word => word.Height).Median());
        var segments = Segments(words);

        // Page slant: median slope of lines long enough to measure.
        var slopes = segments.Where(s => s.Slope.HasValue).Select(s => s.Slope!.Value).ToList();
        var pageSlope = slopes.Count > 0 ? slopes.Median() : 0;
        foreach (var segment in segments) segment.Slope ??= pageSlope;

        var tolerance = height * 0.7;
        var rows = new List<List<Segment>>();
        foreach (var segment in segments.OrderBy(s => s.Left))
        {
            List<Segment>? best = null;
            var bestError = double.MaxValue;
            foreach (var row in rows)
            {
                var last = row[^1];
                if (last.Right > segment.Left + height) continue; // overlaps: a different row
                var error = Math.Abs(segment.YAt(segment.Left) - last.YAt(segment.Left));
                if (error <= tolerance && error < bestError)
                {
                    best = row;
                    bestError = error;
                }
            }
            if (best is null) rows.Add(new List<Segment> { segment });
            else best.Add(segment);
        }

        return rows
            .OrderBy(row => row[0].CenterY - pageSlope * row[0].CenterX)
            .Select(row => Join(row.SelectMany(s => s.Words).OrderBy(w => w.X).ToList(), height))
            .ToList();
    }

    private static string Join(List<OcrWordBox> words, double height)
    {
        var text = new System.Text.StringBuilder(words[0].Text);
        for (var i = 1; i < words.Count; i++)
        {
            var gap = words[i].X - (words[i - 1].X + words[i - 1].Width);
            text.Append(gap > height * ColumnGapHeights ? '\t' : ' ').Append(words[i].Text);
        }
        return text.ToString();
    }

    private static List<Segment> Segments(IReadOnlyList<OcrWordBox> words)
    {
        var segments = new List<Segment>();
        foreach (var group in words.Where(w => w.Line >= 0).GroupBy(w => w.Line))
            segments.Add(new Segment(group.OrderBy(w => w.X).ToList()));
        foreach (var word in words.Where(w => w.Line < 0))
            segments.Add(new Segment(new List<OcrWordBox> { word }));
        return segments;
    }

    private sealed class Segment
    {
        public Segment(List<OcrWordBox> words)
        {
            Words = words;
            Left = words.Min(w => w.X);
            Right = words.Max(w => w.X + w.Width);
            CenterX = words.Average(w => w.X + w.Width / 2);
            CenterY = words.Average(w => w.Y + w.Height / 2);

            var first = words[0];
            var last = words[^1];
            var dx = (last.X + last.Width / 2) - (first.X + first.Width / 2);
            if (words.Count >= 2 && dx > first.Height * 3)
                Slope = ((last.Y + last.Height / 2) - (first.Y + first.Height / 2)) / dx;
        }

        public List<OcrWordBox> Words { get; }
        public double Left { get; }
        public double Right { get; }
        public double CenterX { get; }
        public double CenterY { get; }
        public double? Slope { get; set; }

        public double YAt(double x) => CenterY + (Slope ?? 0) * (x - CenterX);
    }

    private static double Median(this IEnumerable<double> values)
    {
        var sorted = values.OrderBy(value => value).ToList();
        if (sorted.Count == 0) return 0;
        var middle = sorted.Count / 2;
        return sorted.Count % 2 == 1 ? sorted[middle] : (sorted[middle - 1] + sorted[middle]) / 2;
    }
}
