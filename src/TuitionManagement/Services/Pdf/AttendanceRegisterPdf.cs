using System.Globalization;
using System.Text;
using TuitionManagement.Models;

namespace TuitionManagement.Services.Pdf;

/// <summary>
/// Writes the class-wise monthly attendance register as an A4 landscape sheet: students down
/// the rows, days of the month across the columns, with per-student totals on the right.
/// Long classes continue onto further pages, repeating the title and the column header.
/// </summary>
public static class AttendanceRegisterPdf
{
    private const double PageWidth = 842;
    private const double PageHeight = 595;
    private const double Margin = 34;
    private const double RowHeight = 14;

    /// <summary>Top of the column-header band; everything above it is the page title.</summary>
    private const double TableTop = 82;

    private const int RowsPerPage = 28;

    private const double IndexWidth = 16;
    private const double NameWidth = 120;
    private const double AdmissionWidth = 66;
    private const double StatusColumnWidth = 17;
    private const double PercentColumnWidth = 30;

    private static string N(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);

    private static double Y(double top) => PageHeight - top;

    /// <summary>
    /// Helvetica advance widths in thousandths of an em, for ASCII 32..126. Column widths are
    /// tight enough that the usual "half the point size per character" guess lets a long name
    /// walk into the next column, so text placement is measured rather than estimated.
    /// </summary>
    private static readonly int[] HelveticaWidths =
    {
        278, 278, 355, 556, 556, 889, 667, 191, 333, 333, 389, 584, 278, 333, 278, 278,
        556, 556, 556, 556, 556, 556, 556, 556, 556, 556, 278, 278, 584, 584, 584, 556,
        1015, 667, 667, 722, 722, 667, 611, 778, 722, 278, 556, 667, 556, 833, 722, 778,
        667, 722, 722, 667, 611, 722, 667, 944, 667, 667, 611, 278, 278, 278, 469, 556,
        333, 556, 556, 500, 556, 556, 278, 556, 556, 222, 222, 500, 222, 833, 556, 556,
        556, 556, 333, 500, 278, 556, 500, 722, 500, 500, 500, 334, 260, 334, 584,
    };

    private static double Width(string value, double fontSize)
    {
        var units = 0;
        foreach (var ch in value)
            units += ch >= 32 && ch - 32 < HelveticaWidths.Length ? HelveticaWidths[ch - 32] : 556;
        return units * fontSize / 1000.0;
    }

    public static byte[] Create(IReadOnlyList<AttendanceMonthRow> rows, string period, string scope, DateTime generatedOn)
    {
        var dayCount = rows.Count == 0 ? DateTime.DaysInMonth(generatedOn.Year, generatedOn.Month) : rows.Max(r => r.DayMarks.Count);
        var layout = new Layout(dayCount);

        var pages = new List<List<AttendanceMonthRow>>();
        for (var i = 0; i < rows.Count; i += RowsPerPage)
            pages.Add(rows.Skip(i).Take(RowsPerPage).ToList());
        if (pages.Count == 0) pages.Add(new List<AttendanceMonthRow>());

        var streams = new List<string>();
        for (var i = 0; i < pages.Count; i++)
            streams.Add(BuildPage(pages[i], layout, period, scope, generatedOn, i + 1, pages.Count, i == pages.Count - 1));

        var pageCount = pages.Count;
        var fontRegular = 3 + pageCount * 2;
        var fontBold = fontRegular + 1;
        var info = fontBold + 1;

        var objects = new List<string>
        {
            "<< /Type /Catalog /Pages 2 0 R >>",
            $"<< /Type /Pages /Kids [{string.Join(" ", Enumerable.Range(0, pageCount).Select(i => $"{3 + i * 2} 0 R"))}] /Count {pageCount} >>",
        };

        for (var i = 0; i < pageCount; i++)
        {
            objects.Add($"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 {N(PageWidth)} {N(PageHeight)}] " +
                         $"/Resources << /Font << /F1 {fontRegular} 0 R /F2 {fontBold} 0 R >> >> /Contents {4 + i * 2} 0 R >>");
            objects.Add($"<< /Length {Encoding.Latin1.GetByteCount(streams[i])} >>\nstream\n{streams[i]}endstream");
        }

        objects.Add("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>");
        objects.Add("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica-Bold /Encoding /WinAnsiEncoding >>");
        objects.Add("<< /Title (Attendance Register) /Subject (" + Escape(period) + ") /Author (Veers Academy) " +
                    $"/Producer (Tuition Manager) /CreationDate (D:{generatedOn:yyyyMMddHHmmss}) >>");

        return Assemble(objects, info);
    }

    private static string BuildPage(IReadOnlyList<AttendanceMonthRow> rows, Layout layout, string period,
        string scope, DateTime generatedOn, int pageNumber, int pageTotal, bool isLast)
    {
        var sb = new StringBuilder();

        void Text(string font, double size, double x, double top, string value, string color = "0 0 0")
        {
            if (string.IsNullOrEmpty(value)) return;
            sb.Append("BT /").Append(font).Append(' ').Append(N(size)).Append(" Tf ").Append(color)
              .Append(" rg 1 0 0 1 ").Append(N(x)).Append(' ').Append(N(Y(top))).Append(" Tm (")
              .Append(Escape(value)).Append(") Tj ET\n");
        }

        // Marks and totals are centred on the real glyph advance, so a two-digit day number and
        // a single letter both sit dead centre in their column.
        void Center(string font, double size, double cellX, double cellW, double top, string value, string color = "0 0 0")
        {
            if (string.IsNullOrEmpty(value)) return;
            Text(font, size, cellX + (cellW - Width(value, size)) / 2, top, value, color);
        }

        void Line(double x1, double x2, double top, string gray, double width = 0.5)
        {
            sb.Append(gray).Append(" G ").Append(N(width)).Append(" w ").Append(N(x1)).Append(' ').Append(N(Y(top)))
              .Append(" m ").Append(N(x2)).Append(' ').Append(N(Y(top))).Append(" l S\n");
        }

        void Vertical(double x, double fromTop, double toTop, string gray, double width = 0.4)
        {
            sb.Append(gray).Append(" G ").Append(N(width)).Append(" w ").Append(N(x)).Append(' ').Append(N(Y(fromTop)))
              .Append(" m ").Append(N(x)).Append(' ').Append(N(Y(toTop))).Append(" l S\n");
        }

        void Fill(double x, double top, double width, double height, string rgb)
        {
            sb.Append(rgb).Append(" rg ").Append(N(x)).Append(' ').Append(N(Y(top + height)))
              .Append(' ').Append(N(width)).Append(' ').Append(N(height)).Append(" re f\n");
        }

        Text("F2", 13, Margin, 42, "VEERS ACADEMY");
        Text("F1", 9, Margin, 56, "ATTENDANCE REGISTER  -  " + period);
        Text("F1", 9, Margin, 68, "Scope: " + scope);
        Text("F1", 8, PageWidth - Margin - 150, 45, "P Present    A Absent");
        Text("F1", 8, PageWidth - Margin - 150, 57, "L Late       V Leave");
        Text("F1", 8, PageWidth - Margin - 150, 69, "A blank cell was never marked");

        var headerBottom = TableTop + RowHeight;
        Fill(Margin, TableTop, layout.Right - Margin, RowHeight, "0.93 0.94 0.96");
        Center("F2", 7.5, layout.IndexX, layout.IndexW, TableTop + 10, "#");
        Text("F2", 7.5, layout.NameX, TableTop + 10, "Student");
        Text("F2", 7.5, layout.AdmissionX, TableTop + 10, "Admission No");
        for (var day = 1; day <= layout.DayCount; day++)
            Center("F2", 6.5, layout.DayX + (day - 1) * layout.DayW, layout.DayW, TableTop + 10, day.ToString(CultureInfo.InvariantCulture));
        Center("F2", 6.5, layout.PresentX, StatusColumnWidth, TableTop + 10, "P");
        Center("F2", 6.5, layout.AbsentX, StatusColumnWidth, TableTop + 10, "A");
        Center("F2", 6.5, layout.LateX, StatusColumnWidth, TableTop + 10, "L");
        Center("F2", 6.5, layout.LeaveX, StatusColumnWidth, TableTop + 10, "V");
        Center("F2", 6.5, layout.PercentX, PercentColumnWidth, TableTop + 10, "%");

        var top = headerBottom;
        for (var i = 0; i < rows.Count; i++)
        {
            var row = rows[i];
            var band = i % 2 == 1;
            if (band) Fill(Margin, top, layout.Right - Margin, RowHeight, "0.985 0.98 0.96");

            for (var d = 0; d < layout.DayCount && d < row.DayMarks.Count; d++)
            {
                var mark = row.DayMarks[d];
                var cellX = layout.DayX + d * layout.DayW;
                var tint = mark switch
                {
                    AttendanceMark.Absent => "0.992 0.949 0.949",
                    AttendanceMark.Late => "1 0.945 0.902",
                    AttendanceMark.Leave => "0.91 0.941 0.996",
                    _ => null,
                };
                if (tint is not null) Fill(cellX, top, layout.DayW, RowHeight, tint);
                Center("F1", 6.5, cellX, layout.DayW, top + 10, mark);
            }

            Text("F1", 7, layout.IndexX + 2, top + 10,
                ((pageNumber - 1) * RowsPerPage + i + 1).ToString(CultureInfo.InvariantCulture));
            Text("F1", 7, layout.NameX, top + 10, Truncate(row.StudentName, NameWidth - 6, 7));
            Text("F1", 7, layout.AdmissionX, top + 10, Truncate(row.AdmissionNumber, AdmissionWidth - 4, 7));
            Center("F1", 7, layout.PresentX, StatusColumnWidth, top + 10, row.Present.ToString(CultureInfo.InvariantCulture));
            Center("F1", 7, layout.AbsentX, StatusColumnWidth, top + 10, row.Absent.ToString(CultureInfo.InvariantCulture));
            Center("F1", 7, layout.LateX, StatusColumnWidth, top + 10, row.Late.ToString(CultureInfo.InvariantCulture));
            Center("F1", 7, layout.LeaveX, StatusColumnWidth, top + 10, row.Leave.ToString(CultureInfo.InvariantCulture));
            Center("F1", 7, layout.PercentX, PercentColumnWidth, top + 10,
                row.Marked == 0 ? "-" : row.Percent.ToString("0.#", CultureInfo.InvariantCulture));

            top += RowHeight;
        }

        var tableBottom = top;
        for (var t = TableTop; t <= tableBottom + 0.5; t += RowHeight)
            Line(Margin, layout.Right, t, "0.8");

        Vertical(Margin, TableTop, tableBottom, "0.55", 0.8);
        Vertical(layout.Right, TableTop, tableBottom, "0.55", 0.8);
        foreach (var x in new[] { layout.NameX - 2, layout.AdmissionX - 2, layout.DayX - 3, layout.PercentX - 4 })
            Vertical(x, TableTop, tableBottom, "0.7");
        for (var day = 1; day <= layout.DayCount; day++)
            Vertical(layout.DayX + day * layout.DayW, TableTop, tableBottom, "0.88", 0.3);

        var footer = PageHeight - 26;
        if (isLast)
        {
            Text("F1", 8, Margin, footer - 22, "Checked by: ____________________________");
            Text("F1", 8, PageWidth / 2, footer - 22, "Signature: ____________________________");
        }
        Text("F1", 7.5, Margin, footer,
            "Generated by Tuition Manager on " + generatedOn.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture),
            "0.45 0.45 0.45");
        Text("F1", 7.5, layout.Right - 60, footer, $"Page {pageNumber} of {pageTotal}", "0.45 0.45 0.45");

        return sb.ToString();
    }

    /// <summary>Cuts a value down to <paramref name="maxWidth"/> points, marking the cut with an ellipsis.</summary>
    private static string Truncate(string value, double maxWidth, double fontSize)
    {
        if (string.IsNullOrEmpty(value) || Width(value, fontSize) <= maxWidth) return value;

        var budget = maxWidth - Width("...", fontSize);
        var taken = new StringBuilder(value.Length);
        var units = 0;
        foreach (var ch in value)
        {
            var advance = ch >= 32 && ch - 32 < HelveticaWidths.Length ? HelveticaWidths[ch - 32] : 556;
            if ((units + advance) * fontSize / 1000.0 > budget) break;
            units += advance;
            taken.Append(ch);
        }

        return taken.ToString().TrimEnd() + "...";
    }

    private static byte[] Assemble(List<string> objects, int infoNumber)
    {
        var sb = new StringBuilder();
        sb.Append("%PDF-1.4\n%\u00E2\u00E3\u00CF\u00D3\n");

        var offsets = new List<int>();
        for (var i = 0; i < objects.Count; i++)
        {
            offsets.Add(sb.Length);
            sb.Append(i + 1).Append(" 0 obj\n").Append(objects[i]).Append("\nendobj\n");
        }

        var xrefAt = sb.Length;
        sb.Append("xref\n0 ").Append(objects.Count + 1).Append('\n');
        sb.Append("0000000000 65535 f \n");
        foreach (var offset in offsets)
            sb.Append(offset.ToString("D10", CultureInfo.InvariantCulture)).Append(" 00000 n \n");

        sb.Append("trailer\n<< /Size ").Append(objects.Count + 1)
          .Append(" /Root 1 0 R /Info ").Append(infoNumber).Append(" 0 R >>\n")
          .Append("startxref\n").Append(xrefAt).Append("\n%%EOF\n");

        return Encoding.Latin1.GetBytes(sb.ToString());
    }

    private static string Escape(string value)
    {
        var sb = new StringBuilder(value.Length);
        foreach (var ch in value)
        {
            switch (ch)
            {
                case '(': sb.Append("\\("); break;
                case ')': sb.Append("\\)"); break;
                case '\\': sb.Append("\\\\"); break;
                default: sb.Append(ch is < (char)32 or > (char)255 ? '?' : ch); break;
            }
        }
        return sb.ToString();
    }

    private sealed class Layout
    {
        public Layout(int dayCount)
        {
            DayCount = Math.Max(1, dayCount);
            IndexX = Margin;
            IndexW = IndexWidth;
            NameX = IndexX + IndexW + 4;
            AdmissionX = NameX + NameWidth + 4;
            DayX = AdmissionX + AdmissionWidth + 6;

            var totalsWidth = StatusColumnWidth * 4 + PercentColumnWidth;
            DayW = Math.Max(8, (Right - DayX - 6 - totalsWidth - 4) / DayCount);

            PresentX = DayX + DayCount * DayW + 6;
            AbsentX = PresentX + StatusColumnWidth;
            LateX = AbsentX + StatusColumnWidth;
            LeaveX = LateX + StatusColumnWidth;
            PercentX = LeaveX + StatusColumnWidth;
        }

        /// <summary>Right edge of the table; the sheet always spans the printable width.</summary>
        public double Right => PageWidth - Margin;

        public int DayCount { get; }
        public double IndexX { get; }
        public double IndexW { get; }
        public double NameX { get; }
        public double AdmissionX { get; }
        public double DayX { get; }
        public double DayW { get; }
        public double PresentX { get; }
        public double AbsentX { get; }
        public double LateX { get; }
        public double LeaveX { get; }
        public double PercentX { get; }
    }
}
