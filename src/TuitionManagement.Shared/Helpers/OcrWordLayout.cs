using System.Text;

namespace TuitionManagement.Helpers;

/// <summary>A recognized word with its position on the page, in image pixels.</summary>
public readonly record struct OcrWordBox(string Text, double X, double Y, double Width, double Height);

/// <summary>
/// Rebuilds readable text from OCR word boxes. Engines return words in scan order, which
/// scrambles two-column pages (contents/index pages), so words are grouped into lines and
/// lines are ordered column by column.
/// </summary>
public static class OcrWordLayout
{
    /// <summary>Vertical band, as a share of the page width, that must be empty to count as a gutter.</summary>
    private const double MinGutterRatio = 0.025;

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
        if (first.Count < 6 || second.Count < 6 ||
            GroupLines(first).Count < 3 || GroupLines(second).Count < 3)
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

    private static List<string> GroupLines(IReadOnlyList<OcrWordBox> words)
    {
        if (words.Count == 0) return new List<string>();

        var tolerance = Math.Max(2, words.Select(word => word.Height).Median() * 0.6);
        var clusters = new List<List<OcrWordBox>>();
        foreach (var word in words.OrderBy(w => w.Y + w.Height / 2))
        {
            var center = word.Y + word.Height / 2;
            var cluster = clusters.FirstOrDefault(existing =>
                Math.Abs(existing.Average(w => w.Y + w.Height / 2) - center) <= tolerance);
            if (cluster is null) clusters.Add(new List<OcrWordBox> { word });
            else cluster.Add(word);
        }

        return clusters
            .OrderBy(cluster => cluster.Average(word => word.Y))
            .Select(cluster => string.Join(" ", cluster.OrderBy(word => word.X).Select(word => word.Text)))
            .ToList();
    }

    private static double Median(this IEnumerable<double> values)
    {
        var sorted = values.OrderBy(value => value).ToList();
        if (sorted.Count == 0) return 0;
        var middle = sorted.Count / 2;
        return sorted.Count % 2 == 1 ? sorted[middle] : (sorted[middle - 1] + sorted[middle]) / 2;
    }
}
