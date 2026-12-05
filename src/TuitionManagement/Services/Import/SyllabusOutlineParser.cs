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

    private static readonly Regex SubNumber = new(
        @"^(?<num>[0-9]{1,2}(?:\.[0-9]{1,2})+)\s*[.)]?\s+(?<name>\S.*)$");

    private static readonly Regex TopNumber = new(
        @"^(?<num>[0-9]{1,2})\s*[.)]\s+(?<name>\S.*)$");

    private static readonly Regex Bullet = new(
        @"^[\u2022\u25cf\u25cb\u25aa\u25ab\u2023\u2043\-\u2013\u2014*]\s*(?<name>.+)$");

    private static readonly Regex Lettered = new(
        @"^\(?(?<letter>[a-hj-z])[.)]\s+(?<name>\S.*)$", RegexOptions.IgnoreCase);

    private static readonly Regex PageNoise = new(
        @"^(?:page\s*)?[0-9]{1,3}\.?$|^page\s+[0-9]+\s+of\s+[0-9]+$", RegexOptions.IgnoreCase);

    /// <summary>
    /// Front-matter page numbers printed in a column of their own ("iii", "xvi"). Lower-case only:
    /// upper-case romans collide with real words such as "CIVIL" or "MILD".
    /// </summary>
    private static readonly Regex RomanPageNoise = new(@"^[ivxlcdm]{1,7}\.?$");

    private static readonly Regex ChapterPrefix = new(
        @"^(?:chapter|unit|lesson|module)\s*(?:[0-9]{1,3}|[ivxlcdm]{1,8})\b\s*[:\-\u2013\u2014.)]*\s*",
        Options);

    private static readonly Regex NumberPrefix = new(
        @"^(?:[0-9]{1,2}(?:\.[0-9]{1,2})*[.)]?|[a-hj-z][.)])\s+", RegexOptions.IgnoreCase);

    private static readonly Regex BulletLead = new(
        @"^[\u2022\u25cf\u25cb\u25aa\u25ab\u2023\u2043*\u00b7\u2013\u2014-]\s*", Options);

    /// <summary>An entry and its page number: "Notice Writing .... 17", "Nouns  35", "Tenses .58".</summary>
    private static readonly Regex EntryWithPage = new(
        @"^(?<name>.*?)(?:\s*\.{1,}\s*|\s\u2026+\s*|\s{2,}|\s+)(?<page>[0-9]{1,4})\s*$", Options);

    private static readonly Regex ContentsHeading = new(
        @"^(?:contents|index|table of contents)$", Options);

    /// <summary>Titles to ignore on a contents page, including the "No." column header.</summary>
    private static readonly Regex ColumnHeader = new(
        @"^(?:contents|index|table of contents|no)\.?$", Options);

    private static readonly string[] NoiseFragments =
    {
        "prescribed book", "question paper design", "internal assessment", "academic year",
        "maximum marks", "time allowed", "marks distribution", "course structure",
        "page no", "published by", "chapter name", "s.no", "sl.no", "topic name",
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
                currentNumber = int.Parse(top.Groups["num"].Value, System.Globalization.CultureInfo.InvariantCulture);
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
    /// become topics of the entry above them.
    /// </summary>
    private static List<SyllabusImportChapter> ParseContents(List<string> lines)
    {
        var result = new List<SyllabusImportChapter>();
        SyllabusImportChapter? current = null;

        foreach (var line in lines)
        {
            if (IsNoise(line)) continue;

            var (entry, pageNumber) = SplitEntry(line);
            if (entry.Length == 0 || ColumnHeader.IsMatch(entry)) continue;

            var heading = ChapterWord.Match(entry);
            var topic = TopicWord.Match(entry);
            var section = SectionWord.Match(entry);

            if (heading.Success || topic.Success || section.Success)
            {
                var group = heading.Success ? heading : topic.Success ? topic : section;
                entry = Scrub(group.Groups["name"].Value);
                if (entry.Length == 0) continue;
            }

            if (IsSubItem(entry))
            {
                if (current is not null) AddTopic(current, entry);
                continue;
            }

            // On an index every line is an entry of its own, so anything that reads like a short
            // title becomes a chapter; only leftovers (wrapped words, lower-case fragments) trail
            // behind the chapter above them as topics.
            var isChapter = pageNumber is not null ||
                            heading.Success || topic.Success || section.Success ||
                            LooksLikeEntry(entry);
            if (!isChapter)
            {
                if (current is not null) AddTopic(current, entry);
                continue;
            }

            current = AddChapter(result, entry);
        }

        return result;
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
        return char.IsUpper(line[0]) && line.Count(char.IsLetter) >= 3;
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
        var text = Regex.Replace(value.ToLowerInvariant(), @"[^a-z0-9]+", " ").Trim();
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

        var number = int.Parse(top.Groups["num"].Value, System.Globalization.CultureInfo.InvariantCulture);

        // "1. Real Numbers" followed by "1.1 ..." is a chapter heading, not a topic.
        for (var i = index + 1; i < lines.Count && i <= index + 3; i++)
        {
            if (SubNumber.IsMatch(lines[i]) && lines[i].StartsWith($"{number}.", StringComparison.Ordinal))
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
        for (var i = 0; i < Math.Min(2, lines.Count); i++)
            if (ContentsHeading.IsMatch(BulletLead.Replace(lines[i], string.Empty))) return true;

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
                            !Regex.IsMatch(token, @"^[\p{P}\p{S}]+$"))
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
        if (!char.IsUpper(name[0])) return false;
        return name.Count(char.IsLetter) >= 3;
    }

    private static int ParseChapterNumber(string value, int fallback)
    {
        if (int.TryParse(value, out var number)) return number;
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

    private static string Clean(string raw)
    {
        var text = Regex.Replace(raw.Replace('\u00a0', ' '), @"\s+", " ").Trim();
        return text.Trim(' ', '|');
    }
}
