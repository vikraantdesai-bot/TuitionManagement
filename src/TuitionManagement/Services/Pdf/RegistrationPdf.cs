using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;

namespace TuitionManagement.Services.Pdf;

/// <summary>
/// The values carried between the registration screen and its PDF. Kept as display strings so a
/// printed/re-imported form round-trips exactly what was on paper.
/// </summary>
public sealed class RegistrationForm
{
    public string FullName { get; set; } = string.Empty;
    public string GuardianName { get; set; } = string.Empty;
    public string DateOfBirth { get; set; } = string.Empty;
    public string Gender { get; set; } = string.Empty;
    public string ClassName { get; set; } = string.Empty;
    public string AcademicYear { get; set; } = string.Empty;
    public string Subjects { get; set; } = string.Empty;
    /// <summary>Every subject offered in Subject Master; the PDF renders one checkbox for each.</summary>
    public List<string> AvailableSubjects { get; set; } = new();
    public string AdmissionDate { get; set; } = string.Empty;
    public string MonthlyFee { get; set; } = string.Empty;
    public string MobileNumber { get; set; } = string.Empty;
    public string AlternateMobile { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string SchoolName { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public string Remarks { get; set; } = string.Empty;

    public string Get(string key) => key switch
    {
        RegistrationFields.FullName => FullName,
        RegistrationFields.GuardianName => GuardianName,
        RegistrationFields.DateOfBirth => DateOfBirth,
        RegistrationFields.Gender => Gender,
        RegistrationFields.ClassName => ClassName,
        RegistrationFields.AcademicYear => AcademicYear,
        RegistrationFields.Subjects => Subjects,
        RegistrationFields.AdmissionDate => AdmissionDate,
        RegistrationFields.MonthlyFee => MonthlyFee,
        RegistrationFields.MobileNumber => MobileNumber,
        RegistrationFields.AlternateMobile => AlternateMobile,
        RegistrationFields.Email => Email,
        RegistrationFields.SchoolName => SchoolName,
        RegistrationFields.Address => Address,
        RegistrationFields.Remarks => Remarks,
        _ => string.Empty
    };

    /// <summary>Returns false for PDF fields that are not part of the registration form.</summary>
    public bool TrySet(string key, string value)
    {
        switch (key.ToLowerInvariant())
        {
            case RegistrationFields.FullName: FullName = value; return true;
            case RegistrationFields.GuardianName: GuardianName = value; return true;
            case RegistrationFields.DateOfBirth: DateOfBirth = value; return true;
            case RegistrationFields.Gender: Gender = value; return true;
            case RegistrationFields.ClassName: ClassName = value; return true;
            case RegistrationFields.AcademicYear: AcademicYear = value; return true;
            case RegistrationFields.Subjects: Subjects = value; return true;
            case RegistrationFields.AdmissionDate: AdmissionDate = value; return true;
            case RegistrationFields.MonthlyFee: MonthlyFee = value; return true;
            case RegistrationFields.MobileNumber: MobileNumber = value; return true;
            case RegistrationFields.AlternateMobile: AlternateMobile = value; return true;
            case RegistrationFields.Email: Email = value; return true;
            case RegistrationFields.SchoolName: SchoolName = value; return true;
            case RegistrationFields.Address: Address = value; return true;
            case RegistrationFields.Remarks: Remarks = value; return true;
            default: return false;
        }
    }
}

internal static class RegistrationFields
{
    public const string FullName = "fullname";
    public const string GuardianName = "guardianname";
    public const string DateOfBirth = "dateofbirth";
    public const string Gender = "gender";
    public const string ClassName = "classname";
    public const string AcademicYear = "academicyear";
    public const string Subjects = "subjects";
    /// <summary>PDF field names for the subject tick boxes: subject:&lt;SubjectName&gt;.</summary>
    public const string SubjectPrefix = "subject:";
    public const string AdmissionDate = "admissiondate";
    public const string MonthlyFee = "monthlyfee";
    public const string MobileNumber = "mobilenumber";
    public const string AlternateMobile = "alternatemobile";
    public const string Email = "email";
    public const string SchoolName = "schoolname";
    public const string Address = "address";
    public const string Remarks = "remarks";
}

/// <summary>
/// Writes a one-page A4 registration form with real AcroForm text fields (so it can be filled
/// digitally and imported again) and draws the same boxes a blank paper form needs.
/// </summary>
public static class RegistrationPdfWriter
{
    private const double PageWidth = 595;
    private const double PageHeight = 842;
    private const double LabelX = 40;
    private const double FieldX = 175;
    private const double FieldWidth = 380;
    private const double RowGap = 10;
    private const int SubjectColumns = 3;
    private const double SubjectRowHeight = 18;
    private const double SubjectHeaderHeight = 16;

    private sealed record Row(string Key, string Label, double Top, double Height, bool Multiline);

    /// <summary>Where the subject checkbox grid sits; Top is -1 when there are no subjects.</summary>
    private sealed record SubjectBlock(double Top, int RowCount, int Columns);

    /// <summary>Office-set values the parent must not be able to change in the filled PDF.</summary>
    private static readonly HashSet<string> ReadOnlyFields = new() { RegistrationFields.MonthlyFee };

    private static readonly (string Key, string Label, double Height)[] FieldSpecs =
    {
        (RegistrationFields.FullName, "Full Name *", 20),
        (RegistrationFields.GuardianName, "Parent / Guardian", 20),
        (RegistrationFields.DateOfBirth, "Date of Birth (DD/MM/YYYY)", 20),
        (RegistrationFields.Gender, "Gender", 20),
        (RegistrationFields.ClassName, "Class / Grade *", 20),
        (RegistrationFields.AcademicYear, "Academic Year", 20),
        (RegistrationFields.Subjects, "Subjects", 40),
        (RegistrationFields.AdmissionDate, "Admission Date (DD/MM/YYYY)", 20),
        (RegistrationFields.MonthlyFee, "Monthly Fee (Rs.)", 20),
        (RegistrationFields.MobileNumber, "Mobile Number *", 20),
        (RegistrationFields.AlternateMobile, "Alternate Mobile", 20),
        (RegistrationFields.Email, "Email", 20),
        (RegistrationFields.SchoolName, "School Name", 20),
        (RegistrationFields.Address, "Address", 44),
        (RegistrationFields.Remarks, "Remarks", 34),
    };

    public static byte[] Create(RegistrationForm form, string? admissionNumber, DateTime generatedOn)
    {
        var rows = BuildRows(form, out var subjects);
        var content = BuildContent(rows, subjects, form, admissionNumber, generatedOn);

        var rowWidgets = rows.Select(row => Widget(row, form)).ToList();
        var firstSubjectNumber = 8 + rowWidgets.Count;
        var subjectObjects = SubjectObjects(subjects, form, firstSubjectNumber);

        var widgetNumbers = Enumerable.Range(8, rowWidgets.Count)
            .Concat(Enumerable.Range(0, subjectObjects.Count / 3)
                .Select(i => firstSubjectNumber + 3 * i + 2));
        var annots = string.Join(" ", widgetNumbers.Select(n => n + " 0 R"));

        var objects = new List<string>
        {
            // 1: catalog
            $"<< /Type /Catalog /Pages 2 0 R /AcroForm << /Fields [{annots}] /NeedAppearances true " +
            "/DA (/Helv 0 Tf 0 g) /DR << /Font << /Helv 5 0 R >> >> >> >>",
            // 2: page tree
            "<< /Type /Pages /Kids [3 0 R] /Count 1 >>",
            // 3: page
            $"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 {N(PageWidth)} {N(PageHeight)}] " +
            $"/Resources << /Font << /F1 5 0 R /F2 6 0 R >> >> /Contents 4 0 R /Annots [{annots}] >>",
            // 4: content stream
            $"<< /Length {Encoding.Latin1.GetByteCount(content)} >>\nstream\n{content}endstream",
            // 5, 6: fonts
            "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>",
            "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica-Bold /Encoding /WinAnsiEncoding >>",
            // 7: document info
            $"<< /Title (Student Registration Form) /Author (Tuition Manager) /Producer (Tuition Manager) " +
            $"/CreationDate (D:{generatedOn:yyyyMMddHHmmss}) >>",
        };

        objects.AddRange(rowWidgets);
        objects.AddRange(subjectObjects);

        return Assemble(objects);
    }

    private static List<Row> BuildRows(RegistrationForm form, out SubjectBlock subjects)
    {
        var rows = new List<Row>();
        var top = 110d;
        subjects = new SubjectBlock(-1, 0, SubjectColumns);

        foreach (var (key, label, height) in FieldSpecs)
        {
            // Subjects are tick boxes, not a typed field: reserve a block of them in this slot.
            if (key == RegistrationFields.Subjects)
            {
                if (form.AvailableSubjects.Count > 0)
                {
                    // More than four rows would collide with the declaration, so go wider instead of taller.
                    var columns = form.AvailableSubjects.Count > 12 ? 4 : SubjectColumns;
                    var rowCount = (form.AvailableSubjects.Count + columns - 1) / columns;
                    subjects = new SubjectBlock(top, rowCount, columns);
                    top += SubjectHeaderHeight + rowCount * SubjectRowHeight + RowGap;
                }
                continue;
            }

            rows.Add(new Row(key, label, top, height, height > 24));
            top += height + RowGap;
        }
        return rows;
    }

    private static string Widget(Row row, RegistrationForm form)
    {
        var value = Sanitize(form.Get(row.Key));

        var sb = new StringBuilder();
        sb.Append("<< /Type /Annot /Subtype /Widget /FT /Tx ")
          .Append("/T (").Append(row.Key).Append(") ")
          .Append("/TU (").Append(Escape(row.Label)).Append(") ")
          .Append("/F 4 /P 3 0 R ")
          .Append("/Rect [").Append(N(FieldX)).Append(' ').Append(N(Y(row.Top + row.Height)))
          .Append(' ').Append(N(FieldX + FieldWidth)).Append(' ').Append(N(Y(row.Top))).Append("] ")
          .Append("/DA (/Helv 10 Tf 0 g) /BS << /W 0 /S /S >> /Border [0 0 0]");
        var flags = (row.Multiline ? 4096 : 0) | (ReadOnlyFields.Contains(row.Key) ? 1 : 0);
        if (flags != 0) sb.Append(" /Ff ").Append(flags);
        if (value.Length > 0) sb.Append(" /V (").Append(Escape(value)).Append(')');
        sb.Append(" >>");
        return sb.ToString();
    }

    /// <summary>Three objects per subject: the off appearance, the checked appearance, then the widget.</summary>
    private static List<string> SubjectObjects(SubjectBlock block, RegistrationForm form, int firstNumber)
    {
        var objects = new List<string>();
        if (block.Top < 0) return objects;

        var columnWidth = FieldWidth / block.Columns;
        var selected = SelectedSubjects(form);
        for (var i = 0; i < form.AvailableSubjects.Count; i++)
        {
            var name = form.AvailableSubjects[i];
            var x = FieldX + (i % block.Columns) * columnWidth;
            var top = block.Top + SubjectHeaderHeight + (i / block.Columns) * SubjectRowHeight;

            var offNumber = firstNumber + objects.Count;
            objects.Add(CheckAppearance(false));
            objects.Add(CheckAppearance(true));
            objects.Add(SubjectWidget(x, top, name, selected.Contains(name), offNumber, offNumber + 1));
        }
        return objects;
    }

    private static HashSet<string> SelectedSubjects(RegistrationForm form) =>
        new(form.Subjects.Split(new[] { ',', ';' },
                StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries),
            StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Explicit on/off appearances: without them viewers that do not synthesise widget appearances
    /// (including the OS PDF renderer and printers) draw an empty box even when the box is checked.
    /// </summary>
    private static string CheckAppearance(bool isChecked)
    {
        var content = isChecked
            ? "1 1 1 rg 0 0 10 10 re f 0.45 G 0.8 w 0.4 0.4 9.2 9.2 re S 0.1 G 1.6 w 1.6 5.2 m 3.9 2.7 l 8.4 8.2 l S\n"
            : "1 1 1 rg 0 0 10 10 re f 0.45 G 0.8 w 0.4 0.4 9.2 9.2 re S\n";
        return $"<< /Type /XObject /Subtype /Form /BBox [0 0 10 10] /Resources << >> " +
               $"/Length {Encoding.Latin1.GetByteCount(content)} >>\nstream\n{content}endstream";
    }

    private static string SubjectWidget(double x, double top, string name, bool isChecked, int offNumber, int onNumber)
    {
        var sb = new StringBuilder();
        sb.Append("<< /Type /Annot /Subtype /Widget /FT /Btn /F 4 /P 3 0 R ")
          .Append("/T (").Append(Escape(RegistrationFields.SubjectPrefix + name)).Append(") ")
          .Append("/TU (").Append(Escape(name)).Append(") ")
          .Append("/Rect [").Append(N(x)).Append(' ').Append(N(Y(top + 12)))
          .Append(' ').Append(N(x + 10)).Append(' ').Append(N(Y(top + 2))).Append("] ")
          .Append("/AP << /N << /Off ").Append(offNumber).Append(" 0 R /Yes ").Append(onNumber)
          .Append(" 0 R >> >> /Border [0 0 0] /MK << /CA (4) >> ");
        sb.Append(isChecked ? "/V /Yes /AS /Yes" : "/AS /Off");
        sb.Append(" >>");
        return sb.ToString();
    }

    private static string BuildContent(IReadOnlyList<Row> rows, SubjectBlock subjects, RegistrationForm form,
        string? admissionNumber, DateTime generatedOn)
    {
        var sb = new StringBuilder();

        void Text(string font, double size, double x, double top, string text, string color = "0 0 0")
        {
            if (text.Length == 0) return;
            sb.Append("BT /").Append(font).Append(' ').Append(N(size)).Append(" Tf ").Append(color)
              .Append(" rg 1 0 0 1 ").Append(N(x)).Append(' ').Append(N(Y(top))).Append(" Tm (")
              .Append(Escape(text)).Append(") Tj ET\n");
        }

        void Rule(double top, double width, string gray)
        {
            sb.Append(gray).Append(" G 0.7 w ").Append(N(LabelX)).Append(' ').Append(N(Y(top)))
              .Append(" m ").Append(N(LabelX + width)).Append(' ').Append(N(Y(top))).Append(" l S\n");
        }

        void Box(double top, double height)
        {
            sb.Append("0.72 G 0.8 w ").Append(N(FieldX)).Append(' ').Append(N(Y(top + height)))
              .Append(' ').Append(N(FieldWidth)).Append(' ').Append(N(height)).Append(" re S\n");
        }

        Text("F2", 16, LabelX, 56, "VEERS ACADEMY");
        Text("F1", 10, LabelX, 74, "STUDENT REGISTRATION FORM");
        Rule(84, 515, "0.35");
        Text("F2", 9, LabelX, 102, "STUDENT DETAILS");

        foreach (var row in rows)
        {
            Text("F1", 9, LabelX, row.Top + 14, row.Label);
            Box(row.Top, row.Height);
        }

        if (subjects.Top >= 0)
        {
            Text("F2", 9, LabelX, subjects.Top + 12, "SUBJECTS");
            var columnWidth = FieldWidth / subjects.Columns;
            for (var i = 0; i < form.AvailableSubjects.Count; i++)
            {
                var x = FieldX + (i % subjects.Columns) * columnWidth;
                var top = subjects.Top + SubjectHeaderHeight + (i / subjects.Columns) * SubjectRowHeight;
                sb.Append("0.72 G 0.7 w ").Append(N(x)).Append(' ').Append(N(Y(top + 12)))
                  .Append(" 10 10 re S\n");
                Text("F1", 9, x + 14, top + 11, form.AvailableSubjects[i]);
            }
        }

        var bottom = rows[^1].Top + rows[^1].Height;
        var decl = bottom + 32;

        Text("F2", 9, LabelX, decl, "DECLARATION");
        Text("F1", 9, LabelX, decl + 16, "I confirm that the details given above are correct and agree to the tuition terms.");
        Text("F1", 9, LabelX, decl + 50, "Parent / Guardian signature: ______________________________");
        Text("F1", 9, 330, decl + 50, "Date: ____________________");
        Text("F2", 9, LabelX, decl + 84, "FOR OFFICE USE ONLY");
        Text("F1", 9, LabelX, decl + 102,
            string.IsNullOrWhiteSpace(admissionNumber)
                ? "Admission No: ____________________"
                : "Admission No: " + admissionNumber.Trim());
        Text("F1", 9, 330, decl + 102, "Received by: ____________________");
        Text("F1", 8, LabelX, 812,
            "Generated by Tuition Manager on " + generatedOn.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture),
            "0.45 0.45 0.45");

        return sb.ToString();
    }

    private static byte[] Assemble(List<string> objects)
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

        sb.Append("trailer\n<< /Size ").Append(objects.Count + 1).Append(" /Root 1 0 R /Info 7 0 R >>\n")
          .Append("startxref\n").Append(xrefAt).Append("\n%%EOF\n");

        return Encoding.Latin1.GetBytes(sb.ToString());
    }

    private static double Y(double top) => PageHeight - top;

    private static string N(double value) => value.ToString("0.###", CultureInfo.InvariantCulture);

    private static string Sanitize(string? value) =>
        string.IsNullOrEmpty(value) ? string.Empty : value.Replace("\r", " ").Replace("\n", " ").Trim();

    /// <summary>PDF literal-string escaping. Characters outside WinAnsi become '?'.</summary>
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
                default:
                    sb.Append(ch is < (char)32 or > (char)255 ? '?' : ch);
                    break;
            }
        }
        return sb.ToString();
    }
}

public sealed record RegistrationPdfReadResult(RegistrationForm Form, int FieldsFound);

/// <summary>
/// Reads a registration PDF back into <see cref="RegistrationForm"/>. Prefers AcroForm field values
/// (the form filled digitally, on a phone/desktop); falls back to the text layer of scanned or
/// OCR'd PDFs, where it looks for "Label: value" pairs.
/// </summary>
public static class RegistrationPdfReader
{
    private static readonly (string Key, string Label)[] Labels =
    {
        (RegistrationFields.AlternateMobile, "Alternate Mobile"),
        (RegistrationFields.GuardianName, "Parent / Guardian"),
        (RegistrationFields.DateOfBirth, "Date of Birth"),
        (RegistrationFields.AdmissionDate, "Admission Date"),
        (RegistrationFields.AcademicYear, "Academic Year"),
        (RegistrationFields.MobileNumber, "Mobile Number"),
        (RegistrationFields.MonthlyFee, "Monthly Fee"),
        (RegistrationFields.ClassName, "Class / Grade"),
        (RegistrationFields.SchoolName, "School Name"),
        (RegistrationFields.Subjects, "Subjects"),
        (RegistrationFields.FullName, "Full Name"),
        (RegistrationFields.Gender, "Gender"),
        (RegistrationFields.Email, "Email"),
        (RegistrationFields.Address, "Address"),
        (RegistrationFields.Remarks, "Remarks"),
    };

    public static RegistrationPdfReadResult Read(byte[] pdf)
    {
        if (pdf.Length < 8 || !Encoding.Latin1.GetString(pdf, 0, 4).StartsWith("%PDF", StringComparison.Ordinal))
            throw new InvalidDataException("That file is not a PDF.");

        var text = Encoding.Latin1.GetString(pdf);
        var form = new RegistrationForm();
        var (found, hasFields) = ReadFields(text, form);

        // A form PDF with empty fields is a blank template, not a scanned page: don't guess from its labels.
        if (found == 0 && !hasFields) found = ReadTextLayer(pdf, form);

        return new RegistrationPdfReadResult(form, found);
    }

    private static (int Found, bool HasFields) ReadFields(string text, RegistrationForm form)
    {
        var found = 0;
        var hasFields = false;
        var hasSubjectBoxes = false;
        var subjects = new List<string>();

        foreach (var chunk in text.Split("endobj", StringSplitOptions.None))
        {
            if (!Regex.IsMatch(chunk, @"/Subtype\s*/Widget")) continue;
            hasFields = true;

            var name = ReadString(chunk, "/T");
            if (string.IsNullOrWhiteSpace(name)) continue;

            var key = name.Trim();
            if (key.StartsWith(RegistrationFields.SubjectPrefix, StringComparison.OrdinalIgnoreCase))
            {
                hasSubjectBoxes = true;
                if (IsChecked(chunk)) subjects.Add(key[RegistrationFields.SubjectPrefix.Length..].Trim());
                continue;
            }

            var value = ReadString(chunk, "/V");
            if (value is null) continue;

            if (form.TrySet(key, value.Trim())) found++;
        }

        if (hasSubjectBoxes)
        {
            form.Subjects = string.Join(", ", subjects);
            found += subjects.Count;
        }

        return (found, hasFields);
    }

    private static bool IsChecked(string chunk) =>
        Regex.IsMatch(chunk, @"/V\s*/Yes\b") || Regex.IsMatch(chunk, @"/AS\s*/Yes\b");

    private static string? ReadString(string chunk, string key)
    {
        var match = Regex.Match(chunk,
            "(?<![A-Za-z0-9])" + Regex.Escape(key) + @"\s*(\((?:\\.|[^\\)])*\)|<[0-9A-Fa-f\s]*>)",
            RegexOptions.Singleline);
        return match.Success ? Decode(match.Groups[1].Value) : null;
    }

    private static string Decode(string token)
    {
        if (token.Length == 0) return string.Empty;

        if (token[0] == '<')
        {
            var hex = Regex.Replace(token[1..^1], @"\s", "");
            if (hex.Length % 2 == 1) hex += "0";
            var bytes = new byte[hex.Length / 2];
            for (var i = 0; i < bytes.Length; i++)
                bytes[i] = Convert.ToByte(hex.Substring(i * 2, 2), 16);

            if (bytes.Length >= 2 && bytes[0] == 0xFE && bytes[1] == 0xFF)
                return Encoding.BigEndianUnicode.GetString(bytes, 2, bytes.Length - 2);
            return Encoding.Latin1.GetString(bytes);
        }

        if (token[0] == '(') return Unescape(token[1..^1]);
        return token.TrimStart('/');
    }

    private static string Unescape(string value)
    {
        var sb = new StringBuilder(value.Length);
        for (var i = 0; i < value.Length; i++)
        {
            if (value[i] != '\\' || i + 1 >= value.Length)
            {
                sb.Append(value[i]);
                continue;
            }

            var next = value[++i];
            switch (next)
            {
                case 'n': sb.Append('\n'); break;
                case 'r': sb.Append('\r'); break;
                case 't': sb.Append('\t'); break;
                case 'b': sb.Append('\b'); break;
                case 'f': sb.Append('\f'); break;
                case '\r':
                    if (i + 1 < value.Length && value[i + 1] == '\n') i++;
                    break;
                case '\n': break;
                default:
                    if (next is >= '0' and <= '7')
                    {
                        var octal = new StringBuilder().Append(next);
                        for (var k = 0; k < 2 && i + 1 < value.Length && value[i + 1] is >= '0' and <= '7'; k++)
                            octal.Append(value[++i]);
                        sb.Append((char)Convert.ToInt32(octal.ToString(), 8));
                    }
                    else sb.Append(next);
                    break;
            }
        }
        return sb.ToString();
    }

    private static int ReadTextLayer(byte[] pdf, RegistrationForm form)
    {
        var tokens = new List<string>();
        foreach (var stream in Streams(pdf))
        {
            var content = Encoding.Latin1.GetString(stream);
            foreach (Match m in Regex.Matches(content, @"\((?<s>(?:\\.|[^\\)])*)\)\s*Tj", RegexOptions.Singleline))
                tokens.Add(Unescape(m.Groups["s"].Value));
            foreach (Match m in Regex.Matches(content, @"\[(?<arr>(?:[^\[\]]|\\.)*)\]\s*TJ", RegexOptions.Singleline))
                foreach (Match s in Regex.Matches(m.Groups["arr"].Value, @"\((?<s>(?:\\.|[^\\)])*)\)"))
                    tokens.Add(Unescape(s.Groups["s"].Value));
        }

        var joined = Regex.Replace(string.Join(" ", tokens), @"\s+", " ").Trim();
        if (joined.Length == 0) return 0;

        var alternation = string.Join("|", Labels.Select(l => Regex.Escape(l.Label)));
        var pattern = $@"(?<l>{alternation})\s*\*?\s*[:\-]?\s*(?<v>.*?)(?=\s*(?:{alternation})\s*\*?\s*[:\-]|$)";
        var found = 0;
        foreach (Match match in Regex.Matches(joined, pattern, RegexOptions.IgnoreCase | RegexOptions.Singleline))
        {
            var label = Labels.FirstOrDefault(l =>
                string.Equals(l.Label, match.Groups["l"].Value.Trim(), StringComparison.OrdinalIgnoreCase));
            if (label.Key is null) continue;

            var value = match.Groups["v"].Value.Trim().TrimEnd('-', ':', '|').Trim();
            if (value.Length == 0) continue;
            if (form.TrySet(label.Key, value)) found++;
        }
        return found;
    }

    private static IEnumerable<byte[]> Streams(byte[] pdf)
    {
        var text = Encoding.Latin1.GetString(pdf);
        var index = 0;
        while (true)
        {
            var start = text.IndexOf("stream", index, StringComparison.Ordinal);
            if (start < 0) yield break;

            var dataStart = start + "stream".Length;
            if (dataStart < text.Length && text[dataStart] == '\r') dataStart++;
            if (dataStart < text.Length && text[dataStart] == '\n') dataStart++;

            var end = text.IndexOf("endstream", dataStart, StringComparison.Ordinal);
            if (end < 0) yield break;

            var dict = text[Math.Max(0, start - 400)..start];
            var raw = new byte[end - dataStart];
            Array.Copy(pdf, dataStart, raw, 0, raw.Length);
            index = end + "endstream".Length;

            if (dict.Contains("/FlateDecode", StringComparison.Ordinal) && TryInflate(raw, out var inflated))
                yield return inflated;
            else
                yield return raw;
        }
    }

    private static bool TryInflate(byte[] raw, out byte[] result)
    {
        result = Array.Empty<byte>();
        if (raw.Length < 4) return false;

        // Scanners and Acrobat write zlib-wrapped deflate; a few tools write raw deflate.
        foreach (var zlib in new[] { true, false })
        {
            try
            {
                using var input = new MemoryStream(raw);
                using var output = new MemoryStream();
                if (zlib)
                {
                    using var stream = new ZLibStream(input, CompressionMode.Decompress);
                    stream.CopyTo(output);
                }
                else
                {
                    input.Seek(2, SeekOrigin.Begin);
                    using var stream = new DeflateStream(input, CompressionMode.Decompress);
                    stream.CopyTo(output);
                }

                result = output.ToArray();
                return result.Length > 0;
            }
            catch
            {
                // Try the next framing.
            }
        }
        return false;
    }
}
