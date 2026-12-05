using System.Text.RegularExpressions;
using TuitionManagement.Models;

namespace TuitionManagement.Services.Import;

/// <summary>
/// Turns raw syllabus text (PDF text, OCR output or a single spreadsheet column) into chapters
/// and topics. Understands "Chapter 1: ..." / "Unit I ..." headings, plain "1. Title" chapter
/// lists, numbered sub-topics (1.1, 2.3), bullets and plain list lines.
/// Contents/index pages are read differently: every listed entry with a page number is a chapter.
/// </summary>
public static class SyllabusOutlineParser
{
    private const RegexOptions Options = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;

    private static readonly Regex ChapterWord = new(
        @"^(?:chapter|unit|lesson|module)\s*(?<num>[0-9]{1,3}|[ivxlcdm]{1,8})\b\s*[:\-\u2013\u2014.)]*\s*(?<name>.*)$",
        Options);

    private static readonly Regex TopicWord = new(
        @"^\s*topic\s*(?<num>[0-9]{1,3})\b\s*[:\-\u2013\u2014.)]*\s*(?<name>.*)$", Options);

    private static readonly Regex SectionWord = new(
        @"^\s*section\s*[0-9a-z]{1,3}\b\s*[:\-\u2013\u2014.)]*\s*(?<name>.*)$", Options);

    /// <summary>A digit in ASCII or Devanagari (Marathi/Hindi books print १, २, ३…).</summary>
    private const string Digit = @"[0-9\u0966-\u096F]";

    private static readonly Regex SubNumber = new(
        $@"^(?<num>{Digit}{{1,2}}(?:\.{Digit}{{1,2}})+)\s*[.)]?\s+(?<name>\S.*)$");

    private static readonly Regex TopNumber = new(
        $@"^(?<num>{Digit}{{1,2}})\s*[.)]\s+(?<name>\S.*)$");

    private static readonly Regex Bullet = new(
        @"^[\u2022\u25cf\u25cb\u25aa\u25ab\u2023\u2043\-\u2013\u2014*]\s*(?<name>.+)$");

    private static readonly Regex Lettered = new(
        @"^\(?(?<letter>[a-hj-z])[.)]\s+(?<name>\S.*)$", RegexOptions.IgnoreCase);

    private static readonly Regex PageNoise = new(
        $@"^(?:page\s*)?{Digit}{{1,3}}\.?$|^page\s+[0-9]+\s+of\s+[0-9]+$", RegexOptions.IgnoreCase);

    /// <summary>
    /// Front-matter page numbers printed in a column of their own ("iii", "xvi"). Lower-case only:
    /// upper-case romans collide with real words such as "CIVIL" or "MILD".
    /// </summary>
    private static readonly Regex RomanPageNoise = new(@"^[ivxlcdm]{1,7}\.?$");

    private static readonly Regex ChapterPrefix = new(
        @"^(?:chapter|unit|lesson|module)\s*(?:[0-9]{1,3}|[ivxlcdm]{1,8})\b\s*[:\-\u2013\u2014.)]*\s*",
        Options);

    private static readonly Regex NumberPrefix = new(
        $@"^(?:{Digit}{{1,2}}(?:\.{Digit}{{1,2}})*[.)]?|[a-hj-z][.)])\s+", RegexOptions.IgnoreCase);

    private static readonly Regex BulletLead = new(
        @"^[\u2022\u25cf\u25cb\u25aa\u25ab\u2023\u2043*\u00b7\u2013\u2014-]\s*", Options);

    /// <summary>An entry and its page number: "Notice Writing .... 17", "Nouns  35", "Tenses .58".</summary>
    private static readonly Regex EntryWithPage = new(
        $@"^(?<name>.*?)(?:\s*\.{{1,}}\s*|\s\u2026+\s*|\s{{2,}}|\s+)(?<page>{Digit}{{1,4}})\s*$", Options);

    /// <summary>Contents headings, including Marathi/Hindi ones (अनुक्रमणिका, विषयसूची…).</summary>
    private static readonly Regex ContentsHeading = new(
        @"^(?:contents|index|table of contents|\u0905\u0928\u0941\u0915\u094d\u0930\u092e\u0923\u093f\u0915\u093e|\u0905\u0928\u0941\u0915\u094d\u0930\u092e\u093e\u0923\u093f\u0915\u093e|\u0905\u0928\u0941\u0915\u094d\u0930\u092e\u0923\u0940|\u0905\u0928\u0941\u0915\u094d\u0930\u092e|\u0935\u093f\u0937\u092f\s?\u0938\u0942\u091a\u0940|\u092a\u093e\u0920\s?\u0938\u0942\u091a\u0940)$", Options);

    /// <summary>A cell that is only a page number: digits, or a lower-case roman numeral (front matter).</summary>
    private static readonly Regex PageCell = new($@"^(?:{Digit}{{1,4}}|[ivxlcdm]{{1,7}})\.?$");

    /// <summary>A cell that is only an entry number: "7.", "(3)", "४.".</summary>
    private static readonly Regex NumberCell = new($@"^\(?{Digit}{{1,3}}[.)]?$");

    /// <summary>Leading entry number on a title: "7. ", "(3) ", "४. ".</summary>
    private static readonly Regex LeadingNumber = new($@"^\(?{Digit}{{1,3}}\s*[.)]\s*");

    /// <summary>A theme/part band that groups the numbered lessons under it.</summary>
    private static readonly Regex GroupHeading = new(
        @"^(?:theme|block|strand)\s+(?:[a-z]|[0-9]{1,2}|[ivx]{1,4})\b", Options);

    /// <summary>"Part I - Evelyn Glennie": a part of the chapter above (an all-caps PART band is a group heading instead).</summary>
    private static readonly Regex PartLine = new(@"^part\s+(?:[a-z]|[0-9]{1,2}|[ivx]{1,4})\b", Options);

    /// <summary>Book front and back matter: listed on a contents page, never taught as a lesson.</summary>
    private static readonly string[] FrontBackMatter =
    {
        "foreword", "preface", "letter to the student", "a letter to the student", "your journey through this book",
        "about the book", "about this book", "how to use this book", "note to the teacher", "note for the teacher",
        "a note for the teachers", "acknowledgements", "acknowledgments", "glossary", "image credits",
        "photo credits", "bibliography", "references", "answers", "answer key", "appendix",
    };

    /// <summary>Titles to ignore on a contents page, including the "No." column header.</summary>
    private static readonly Regex ColumnHeader = new(
        @"^(?:contents|index|table of contents|no)\.?$", Options);

    private static readonly string[] NoiseFragments =
    {
        "prescribed book", "question paper design", "internal assessment", "academic year",
        "maximum marks", "time allowed", "marks distribution", "course structure",
        "page no", "published by", "chapter name", "s.no", "sl.no", "topic name",
        // Marathi/Hindi contents column headers: "अ.क्र", "पाठाचे नाव", "पृष्ठ क्र.".
        "\u0905.\u0915\u094d\u0930", "\u092a\u093e\u0920\u093e\u091a\u0947 \u0928\u093e\u0935", "\u092a\u0943\u0937\u094d\u0920 \u0915\u094d\u0930", "\u0905\u0928\u0941\u0915\u094d\u0930\u092e\u093e\u0902\u0915",
    };

    /// <summary>Study aids that repeat under every entry; they are topics, never chapters.</summary>
    private static readonly string[] SubItemPhrases =
    {
        "cbse focus", "cbse extra", "cbse extras", "ncert solutions", "self assessment",
        "quick revision", "answer key",
    };

    public static List<SyllabusImportChapter> Parse(string? text)
    {
        var result = new List<SyllabusImportChapter>();
        if (string.IsNullOrWhiteSpace(text)) return result;

        var lines = JoinSplitHeadings(
            SplitLines(text).Select(Clean).Where(line => line.Length > 0).ToList());
        if (IsContentsPage(lines)) return ParseContents(lines);

        // Tabs mark table columns (see OcrWordLayout); outside a contents page they are just spaces.
        lines = lines.Select(line => line.Replace('\t', ' ')).ToList();

        SyllabusImportChapter? current = null;
        var currentNumber = 0;

        for (var i = 0; i < lines.Count; i++)
        {
            var line = lines[i];
            if (IsNoise(line) || ContentsHeading.IsMatch(BulletLead.Replace(line, string.Empty))) continue;

            var word = ChapterWord.Match(line);
            if (word.Success)
            {
                var title = CleanName(word.Groups["name"].Value);
                if (title.Length == 0) title = $"Chapter {word.Groups["num"].Value}";
                current = AddChapter(result, title);
                currentNumber = ParseChapterNumber(word.Groups["num"].Value, currentNumber + 1);
                continue;
            }

            var top = TopNumber.Match(line);
            if (top.Success && IsChapterLine(top, current, currentNumber, lines, i))
            {
                current = AddChapter(result, CleanName(top.Groups["name"].Value));
                currentNumber = int.Parse(ToAsciiDigits(top.Groups["num"].Value), System.Globalization.CultureInfo.InvariantCulture);
                continue;
            }

            var topic = TopicName(line, top);
            if (topic is null) continue;

            if (current is null)
            {
                current = AddChapter(result, "General");
                currentNumber = 0;
            }
            if (!string.Equals(topic, current.Name, StringComparison.OrdinalIgnoreCase))
                AddTopic(current, topic);
        }

        return result;
    }

    /// <summary>
    /// Reads a contents/index page: each listed entry becomes a chapter, because that is what
    /// the teacher then plans lessons against. Repeated study aids (CBSE Focus and friends)
    /// become topics of the entry above them. Group bands ("THEME A — ...") and front/back
    /// matter (Foreword, Glossary) are not lessons and are left out; a title that wraps onto a
    /// second line is joined back together.
    /// </summary>
    private static List<SyllabusImportChapter> ParseContents(List<string> lines)
    {
        var result = new List<SyllabusImportChapter>();
        SyllabusImportChapter? current = null;
        var previousWasChapter = false;

        // Anything above the "Contents" heading is the book's title band, not an entry.
        var headingAt = lines.Take(3).ToList().FindIndex(line =>
            ContentsHeading.IsMatch(Scrub(BulletLead.Replace(line.Replace('\t', ' '), string.Empty))));
        if (headingAt > 0) lines = lines.Skip(headingAt).ToList();

        var rows = lines.Where(line => !IsNoise(line)).Select(ReadRow).ToList();
        // When most lessons are numbered, an unnumbered all-caps band without a page number is a
        // group heading above them, not a lesson of its own.
        var numbered = rows.Count(row => LeadingNumber.IsMatch(row.Entry));

        foreach (var (rawEntry, pageNumber) in rows)
        {
            var entry = rawEntry;
            if (entry.Length == 0 || ColumnHeader.IsMatch(entry) || ContentsHeading.IsMatch(entry)) continue;

            if (IsFrontBackMatter(entry) || IsGroupHeading(entry, pageNumber, numbered))
            {
                previousWasChapter = false;
                continue;
            }

            var heading = ChapterWord.Match(entry);
            var topic = TopicWord.Match(entry);
            var section = SectionWord.Match(entry);

            if (heading.Success || topic.Success || section.Success)
            {
                var group = heading.Success ? heading : topic.Success ? topic : section;
                entry = Scrub(group.Groups["name"].Value);
                if (entry.Length == 0) continue;
            }

            // Study aids, and "Part I - Evelyn Glennie" under a chapter, belong to the chapter above.
            if (IsSubItem(entry) || (current is not null && PartLine.IsMatch(entry)))
            {
                if (current is not null) AddTopic(current, entry);
                previousWasChapter = false;
                continue;
            }

            // "in Rural Areas" under "11. Grassroots Democracy — Part 2: Local Government".
            if (previousWasChapter && current is not null && StartsLowerCase(entry))
            {
                current.Name = CleanName($"{current.Name} {entry}");
                continue;
            }

            // On an index every line is an entry of its own, so anything that reads like a short
            // title becomes a chapter; only leftovers (wrapped words, lower-case fragments) trail
            // behind the chapter above them as topics.
            var isChapter = pageNumber is not null ||
                            heading.Success || topic.Success || section.Success ||
                            LeadingNumber.IsMatch(entry) ||
                            LooksLikeEntry(entry);
            if (!isChapter)
            {
                if (current is not null) AddTopic(current, entry);
                previousWasChapter = false;
                continue;
            }

            current = AddChapter(result, entry);
            previousWasChapter = true;
        }

        return result;
    }

    /// <summary>
    /// One contents row. OCR writes a wide gap as a tab, so a row may hold several cells:
    /// number | title | author | handwritten note | page. The title is the first real text cell;
    /// author, notes and the page number are dropped.
    /// </summary>
    private static (string Entry, string? Page) ReadRow(string line)
    {
        var cells = line.Split('\t')
            .Select(cell => Scrub(BulletLead.Replace(cell.Trim(), string.Empty)))
            .Where(cell => cell.Length > 0)
            .ToList();
        if (cells.Count == 0) return (string.Empty, null);

        string? page = null;
        if (cells.Count > 1 && PageCell.IsMatch(cells[^1]))
        {
            page = cells[^1];
            cells.RemoveAt(cells.Count - 1);
        }

        var number = string.Empty;
        while (cells.Count > 1 && NumberCell.IsMatch(cells[0]))
        {
            number = cells[0];
            cells.RemoveAt(0);
        }

        // A short scrap in the margin ("T-1", a tick) before the real title.
        while (cells.Count > 1 && LetterCount(cells[0]) <= 3 && !NumberCell.IsMatch(cells[0]))
            cells.RemoveAt(0);

        var title = cells[0];
        if (page is null && cells.Count == 1)
        {
            var (name, trailingPage) = SplitEntry(title);
            title = name;
            page = trailingPage;
        }

        var entry = CleanTitle(number.Length > 0 ? $"{number} {title}" : title);
        return (entry, page);
    }

    /// <summary>
    /// Removes handwriting and OCR scraps that stuck to a printed title: ticks, circled numbers,
    /// "done (22/6/26)", "elon@ß". On a Devanagari title any Latin letters or ASCII digits are
    /// handwriting; on a Latin title, symbol-laden tokens and an unclosed "(" are.
    /// </summary>
    private static string CleanTitle(string value)
    {
        var text = Regex.Replace(value, @"[\u2460-\u24FF\u2713-\u2717\u221A]", " ");

        var lead = LeadingNumber.Match(text);
        var number = lead.Success ? lead.Value.Trim() : string.Empty;
        var body = lead.Success ? text[lead.Length..] : text;

        var devanagari = body.Count(ch => ch is >= '\u0900' and <= '\u097F');
        var latin = body.Count(ch => ch is >= 'A' and <= 'Z' or >= 'a' and <= 'z');
        if (devanagari > latin)
        {
            body = Regex.Replace(body, @"[A-Za-z0-9][A-Za-z0-9@#%&*=~^_|/\\.\-:']*", " ");
            body = Regex.Replace(body, @"\(\s*\)", " ");
        }
        else
        {
            // A "(" that never closes opens a handwritten note: "Locating Places on the Earth (Doone".
            var open = body.LastIndexOf('(');
            if (open >= 0 && body.IndexOf(')', open) < 0) body = body[..open];

            var tokens = body.Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Where(token => !Regex.IsMatch(token, @"[@#%*=~^_|<>{}\[\]\\\u00df]"))
                .ToList();
            body = string.Join(' ', tokens);
        }

        body = CleanName(Regex.Replace(body, @"\s+", " "));
        if (body.Length == 0) return string.Empty;
        return number.Length > 0 ? $"{number} {body}" : body;
    }

    private static int LetterCount(string value) => value.Count(char.IsLetter);

    /// <summary>"—" between words is part of a title ("Democracy — Part 1"); CleanName trims it at the ends.</summary>
    private static bool IsDash(string token) => token is "—" or "–" or "-";

    private static bool StartsLowerCase(string value)
    {
        var first = value.FirstOrDefault(char.IsLetter);
        return first != default && char.IsLower(first);
    }

    /// <summary>Starts like a title: an upper-case letter, or a letter of a script without case (Devanagari).</summary>
    private static bool StartsLikeTitle(string value)
    {
        if (value.Length == 0 || !char.IsLetter(value[0])) return false;
        return char.IsUpper(value[0]) || char.ToUpperInvariant(value[0]) == char.ToLowerInvariant(value[0]);
    }

    private static bool IsFrontBackMatter(string entry)
    {
        var key = NormalizeName(entry);
        return FrontBackMatter.Any(item => key == item);
    }

    private static bool IsGroupHeading(string entry, string? page, int numberedEntries)
    {
        if (GroupHeading.IsMatch(entry)) return true;
        if (numberedEntries < 3 || page is not null || LeadingNumber.IsMatch(entry)) return false;
        var cased = entry.Where(char.IsLetter).Where(ch => char.ToUpperInvariant(ch) != char.ToLowerInvariant(ch)).ToList();
        return cased.Count >= 4 && cased.All(char.IsUpper);
    }

    /// <summary>
    /// Book indexes often print the number and the name on separate lines ("Chapter 1" /
    /// "Geometric Twins"). Joined here so both parsers then see a single chapter.
    /// </summary>
    private static List<string> JoinSplitHeadings(List<string> lines)
    {
        var joined = new List<string>(lines.Count);
        for (var i = 0; i < lines.Count; i++)
        {
            var heading = ChapterWord.Match(lines[i]);
            if (heading.Success && CleanName(heading.Groups["name"].Value).Length == 0 &&
                i + 1 < lines.Count && IsTitleLine(lines[i + 1]))
            {
                joined.Add($"{lines[i]} {lines[i + 1]}");
                i++;
                continue;
            }
            joined.Add(lines[i]);
        }
        return joined;
    }

    private static bool IsTitleLine(string line)
    {
        if (IsNoise(line)) return false;
        if (line.Length is < 3 or > 80) return false;
        if (line.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length > 8) return false;
        if (line.EndsWith(':') || line.EndsWith(',')) return false;
        if (ChapterWord.IsMatch(line) || TopNumber.IsMatch(line) || SubNumber.IsMatch(line)) return false;
        if (EntryWithPage.IsMatch(line)) return false;
        return StartsLikeTitle(line) && line.Count(char.IsLetter) >= 3;
    }

    /// <summary>
    /// Combines parsed results from several files: chapters with the same name (ignoring a
    /// leading "Chapter N") are merged and their topics de-duplicated.
    /// </summary>
    public static List<SyllabusImportChapter> Merge(IEnumerable<SyllabusImportChapter> sources)
    {
        var merged = new List<SyllabusImportChapter>();
        foreach (var chapter in sources)
        {
            var key = NormalizeName(chapter.Name);
            var target = merged.FirstOrDefault(existing => NormalizeName(existing.Name) == key);
            if (target is null)
            {
                target = new SyllabusImportChapter { Name = ChapterDisplayName(chapter.Name) };
                merged.Add(target);
            }
            foreach (var topic in chapter.Topics) AddTopic(target, topic);
        }
        return merged.Where(chapter => chapter.Name.Length > 0).ToList();
    }

    /// <summary>
    /// Key used to match an imported chapter/topic against existing data: strips the
    /// "Chapter N:" / "1.1" prefixes, punctuation and casing. A name that is only a number keeps
    /// that number, otherwise every bare "Chapter 1", "Chapter 2" collapses onto the same key.
    /// </summary>
    public static string NormalizeName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return string.Empty;
        var text = CleanName(name);
        var stripped = Key(NumberPrefix.Replace(Key(ChapterPrefix.Replace(text, string.Empty)), string.Empty));
        return stripped.Length > 0 ? stripped : Key(text);
    }

    private static string Key(string value)
    {
        // Letters and digits of any script; marks keep Devanagari vowel signs (ा, ि, े…).
        var text = Regex.Replace(ToAsciiDigits(value.ToLowerInvariant()), @"[^\p{L}\p{M}\p{N}]+", " ").Trim();
        return Regex.Replace(text, @"\s+", " ");
    }

    public static string CleanName(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return string.Empty;
        var text = Regex.Replace(value.Replace('\u00a0', ' '), @"\s+", " ").Trim();
        return text.Trim(' ', '\t', '-', '\u2013', '\u2014', ':', '.', ',', ';', '|');
    }

    /// <summary>Cleans a chapter name and drops a leading "Chapter 1:" / "Unit I" marker.</summary>
    public static string DisplayChapterName(string? value) =>
        CleanName(ChapterPrefix.Replace(CleanName(value), string.Empty));

    /// <summary>Stored name for an imported chapter: numbered, without the "Chapter N" marker.</summary>
    private static string ChapterDisplayName(string name)
    {
        var stripped = DisplayChapterName(name);
        if (stripped.Length == 0) stripped = CleanName(name);
        // "Chapter 3" on its own must not become an empty name.
        return CleanName(NumberPrefix.Replace(stripped, string.Empty));
    }

    private static void AddTopic(SyllabusImportChapter chapter, string topic)
    {
        var name = CleanName(topic);
        if (name.Length == 0) return;
        if (chapter.Topics.Any(existing => NormalizeName(existing) == NormalizeName(name))) return;
        chapter.Topics.Add(name);
    }

    private static SyllabusImportChapter AddChapter(List<SyllabusImportChapter> chapters, string name)
    {
        name = CleanName(name);
        if (name.Length == 0) name = "General";
        var key = NormalizeName(name);
        var existing = chapters.FirstOrDefault(chapter => NormalizeName(chapter.Name) == key);
        if (existing is not null) return existing;
        var created = new SyllabusImportChapter { Name = name };
        chapters.Add(created);
        return created;
    }

    private static bool IsChapterLine(Match top, SyllabusImportChapter? current, int currentNumber, List<string> lines, int index)
    {
        var name = CleanName(top.Groups["name"].Value);
        if (name.Length is 0 or > 90) return false;
        if (name.EndsWith(':') || name.EndsWith(',')) return false;
        if (!char.IsLetter(name[0])) return false;

        var number = int.Parse(ToAsciiDigits(top.Groups["num"].Value), System.Globalization.CultureInfo.InvariantCulture);

        // "1. Real Numbers" followed by "1.1 ..." is a chapter heading, not a topic.
        for (var i = index + 1; i < lines.Count && i <= index + 3; i++)
        {
            if (SubNumber.IsMatch(lines[i]) && ToAsciiDigits(lines[i]).StartsWith($"{number}.", StringComparison.Ordinal))
                return true;
            if (lines[i].Length > 0) break;
        }

        // Otherwise a numbered line starts the chapter list or continues its numbering.
        return current is null || number == currentNumber + 1;
    }

    private static string? TopicName(string line, Match top)
    {
        var sub = SubNumber.Match(line);
        if (sub.Success) return CleanName(sub.Groups["name"].Value);

        if (top.Success)
        {
            var name = CleanName(top.Groups["name"].Value);
            return name.Length == 0 ? null : name;
        }

        var bullet = Bullet.Match(line);
        if (bullet.Success) return CleanName(bullet.Groups["name"].Value);

        var lettered = Lettered.Match(line);
        if (lettered.Success) return CleanName(lettered.Groups["name"].Value);

        return IsPlausibleTopic(line) ? CleanName(line) : null;
    }

    private static bool IsPlausibleTopic(string line)
    {
        if (line.Length is 0 or > 100) return false;
        if (line.EndsWith(':') || line.EndsWith(';')) return false;
        if (line.EndsWith('.') && line.Length > 60) return false;
        if (line.Count(char.IsLetter) < 2) return false;

        var padded = " " + line.ToLowerInvariant() + " ";
        return !padded.Contains(" is ") && !padded.Contains(" are ") &&
               !padded.Contains(" will ") && !padded.Contains(" should ") &&
               !padded.Contains(" can ");
    }

    private static bool IsNoise(string line)
    {
        if (line.Length < 2) return true;
        if (PageNoise.IsMatch(line) || RomanPageNoise.IsMatch(line)) return true;
        // Dates, ticks and stray digits ("31/3/26", "✓ 5") carry no title.
        if (!line.Any(char.IsLetter)) return true;
        var lower = line.ToLowerInvariant();
        return NoiseFragments.Any(fragment => lower.Contains(fragment));
    }

    /// <summary>
    /// A contents page either announces itself at the top or shows by having most of its lines
    /// end in a page number. The heading test comes first because an index whose page numbers sit
    /// in a column of their own never reaches that ratio.
    /// </summary>
    private static bool IsContentsPage(List<string> lines)
    {
        for (var i = 0; i < Math.Min(3, lines.Count); i++)
            if (ContentsHeading.IsMatch(Scrub(BulletLead.Replace(lines[i].Replace('\t', ' '), string.Empty)))) return true;

        var entries = lines.Count(line => EntryWithPage.IsMatch(line));
        return lines.Count >= 6 && entries >= 4 && entries * 2 >= lines.Count;
    }

    /// <summary>Splits "Topic 1 : Notice Writing .... 17" into its name and page number.</summary>
    private static (string Name, string? Page) SplitEntry(string line)
    {
        var text = Scrub(BulletLead.Replace(line, string.Empty));
        var match = EntryWithPage.Match(text);
        if (!match.Success) return (text, null);

        var name = Scrub(match.Groups["name"].Value);
        // "Chapter 2" is a name, not a name plus a page number.
        if (name.Length == 0 || EndsInCounterWord(name)) return (text, null);
        return (name, match.Groups["page"].Value);
    }

    /// <summary>
    /// OCR turns bullet glyphs into mojibake ("å€G", "â€¢") and punctuation scraps. They carry no
    /// meaning and would otherwise stick to the front of every entry on a contents page.
    /// </summary>
    private static string Scrub(string value)
    {
        var tokens = value.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Where(token => !token.Contains('€') && !token.Contains('•') &&
                            (!Regex.IsMatch(token, @"^[\p{P}\p{S}]+$") || IsDash(token)))
            .ToList();
        return CleanName(string.Join(' ', tokens));
    }

    private static bool EndsInCounterWord(string name)
    {
        var words = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0) return false;
        var last = words[^1].TrimEnd('.', ':').ToLowerInvariant();
        return last is "chapter" or "unit" or "lesson" or "module" or "topic" or "section" or "page" or "no" or "s";
    }

    private static bool IsSubItem(string name)
    {
        var normalized = NormalizeName(name);
        return SubItemPhrases.Any(phrase => normalized == phrase || normalized.StartsWith(phrase + " "));
    }

    /// <summary>Title-like index lines such as "Grammar", "Foreword" or "Learning Material Sheets".</summary>
    private static bool LooksLikeEntry(string name)
    {
        if (name.Length is 0 or > 80) return false;
        var words = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length is 0 or > 10) return false;
        if (name.EndsWith(',') || name.EndsWith(':')) return false;
        if (!StartsLikeTitle(name)) return false;
        return name.Count(char.IsLetter) >= 3;
    }

    private static int ParseChapterNumber(string value, int fallback)
    {
        if (int.TryParse(ToAsciiDigits(value), out var number)) return number;
        var roman = RomanToInt(value);
        return roman > 0 ? roman : fallback;
    }

    private static int RomanToInt(string value)
    {
        var map = new Dictionary<char, int> { ['i'] = 1, ['v'] = 5, ['x'] = 10, ['l'] = 50, ['c'] = 100, ['d'] = 500, ['m'] = 1000 };
        var total = 0;
        var previous = 0;
        foreach (var ch in value.ToLowerInvariant().Reverse())
        {
            if (!map.TryGetValue(ch, out var current)) return 0;
            total += current < previous ? -current : current;
            previous = current;
        }
        return total;
    }

    private static IEnumerable<string> SplitLines(string text) =>
        text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');

    /// <summary>Collapses spaces but keeps tabs, which mark table columns in OCR output.</summary>
    private static string Clean(string raw)
    {
        var text = Regex.Replace(raw.Replace('\u00a0', ' '), @"[^\S\t]+", " ");
        text = Regex.Replace(text, @" ?\t[\t ]*", "\t").Trim(' ', '\t', '|');
        return text;
    }

    /// <summary>Devanagari digits (०-९) to ASCII so they can be compared and parsed.</summary>
    private static string ToAsciiDigits(string value)
    {
        if (!value.Any(ch => ch is >= '\u0966' and <= '\u096F')) return value;
        var chars = value.ToCharArray();
        for (var i = 0; i < chars.Length; i++)
            if (chars[i] is >= '\u0966' and <= '\u096F') chars[i] = (char)('0' + (chars[i] - '\u0966'));
        return new string(chars);
    }
}
