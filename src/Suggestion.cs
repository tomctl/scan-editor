// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// Reads pages with the text recognition of Windows (stays on this PC) and suggests name, date, correspondent, type and tags
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

public class Suggestion
{
    public string Name = "";
    public string Datum = "";
    public string Korrespondent = "";
    public string Typ = "";
    public List<string> Tags = new List<string>();

    // For the placeholders: "Jahresabrechnung", "2023", "OG Links"
    public string Art = "";
    public string Zeitraum = ""; // as it always was: only the year of a statement, see Presets.NameGenau
    public string Lage = "";

    // More exact: for a month both, longer = only the year
    public string ZeitraumJahr = "";
    public string ZeitraumMonat = "";

    // "2025-01" or "2025"
    public string PeriodExact()
    {
        return ZeitraumMonat == "" ? ZeitraumJahr : ZeitraumJahr + "-" + ZeitraumMonat;
    }

    // From the rules: what counts as the period if none was read, and a title pattern of its own. null = none
    public string Ersatz;
    public string RegelTitel;

    // date = the one in the document: if it is corrected there, the period follows
    public bool PeriodFromDate(string date)
    {
        return ZeitraumJahr == "" && !string.IsNullOrEmpty(Ersatz) && !string.IsNullOrEmpty(FileNames.DateIso(date ?? ""));
    }

    // Year and month
    public string[] Period(string date)
    {
        if (!PeriodFromDate(date))
            return new[] { ZeitraumJahr, ZeitraumMonat };
        var day = DateTime.Parse(FileNames.DateIso(date), CultureInfo.InvariantCulture);
        if (Ersatz == Rule.MonthBefore)
            day = day.AddMonths(-1);
        return new[]
        {
            day.ToString("yyyy", CultureInfo.InvariantCulture),
            Ersatz == Rule.YearOfDate ? "" : day.ToString("MM", CultureInfo.InvariantCulture),
        };
    }

    public string PeriodExact(string date)
    {
        var x = Period(date);
        return x[1] == "" ? x[0] : x[0] + "-" + x[1];
    }

    [ScriptIgnore]
    public List<Rule> Regeln = new List<Rule>(); // which ones matched

    // With the German recognition, it can also read English well enough to notice it. Then again with the English one, if Windows has it
    public static string Read(string image)
    {
        PageText words;
        return Read(image, out words);
    }

    // words = the same with the places in the image, null = Windows cannot read text
    public static string Read(string image, out PageText words)
    {
        string text = Read(image, true, out words, "de-DE");
        if (!EnglishLetters.Is(text))
            return text;
        PageText englishWords;
        string english = Read(image, false, out englishWords, "en-US", "en-GB", "en-AU", "en-CA", "en-IN");
        if (Readable(english) < Readable(text))
            return text;
        words = englishWords;
        return english;
    }

    // orOther: rather another language than none. Empty = Windows cannot do any of them
    static string Read(string image, bool orOther, out PageText words, params string[] languages)
    {
        words = null;
        Type ocr = WinRt.TypeOf("Media.Ocr.OcrEngine");
        Type dec = WinRt.TypeOf("Graphics.Imaging.BitmapDecoder");
        Type bmp = WinRt.TypeOf("Graphics.Imaging.SoftwareBitmap");
        Type resultType = WinRt.TypeOf("Media.Ocr.OcrResult");
        var m = languages
            .Select(x =>
                WinRt.Call(
                    ocr,
                    "TryCreateFromLanguage",
                    null,
                    Activator.CreateInstance(WinRt.TypeOf("Globalization.Language"), x)
                )
            )
            .FirstOrDefault(x => x != null);
        if (m == null && orOther)
            m = WinRt.Call(ocr, "TryCreateFromUserProfileLanguages", null);
        if (m == null)
            return "";
        using (var s = WinRt.FilePath(image, false))
        {
            var d = WinRt.WaitFor(
                dec.GetMethods()
                    .First(x => x.Name == "CreateAsync" && x.GetParameters().Length == 1)
                    .Invoke(null, new object[] { s }),
                dec
            );
            using (
                var b = (IDisposable)
                    WinRt.WaitFor(
                        dec.GetMethods()
                            .First(x => x.Name == "GetSoftwareBitmapAsync" && x.GetParameters().Length == 0)
                            .Invoke(d, null),
                        bmp
                    )
            )
            {
                var r = WinRt.WaitFor(WinRt.Call(ocr, "RecognizeAsync", m, b), resultType);
                words = Places(r, resultType, b, bmp);
                var z = WinRt.TypeOf("Media.Ocr.OcrLine").GetProperty("Text");
                return string.Join(
                    "\n",
                    ((System.Collections.IEnumerable)resultType.GetProperty("Lines").GetValue(r, null))
                        .Cast<object>()
                        .Select(x => (string)z.GetValue(x, null))
                );
            }
        }
    }

    static PageText Places(object result, Type resultType, object image, Type imageType)
    {
        var line = WinRt.TypeOf("Media.Ocr.OcrLine").GetProperty("Words");
        var word = WinRt.TypeOf("Media.Ocr.OcrWord");
        var text = word.GetProperty("Text");
        var place = word.GetProperty("BoundingRect");
        Func<object, string, double> side = (box, name) => Convert.ToDouble(box.GetType().GetProperty(name).GetValue(box, null));
        Func<object, System.Collections.Generic.IEnumerable<object>> each = x =>
            ((System.Collections.IEnumerable)x).Cast<object>();
        return new PageText
        {
            Width = (int)imageType.GetProperty("PixelWidth").GetValue(image, null),
            Height = (int)imageType.GetProperty("PixelHeight").GetValue(image, null),
            Angle = Convert.ToDouble(resultType.GetProperty("TextAngle").GetValue(result, null) ?? 0.0),
            Lines = each(resultType.GetProperty("Lines").GetValue(result, null))
                .Select(l =>
                    each(line.GetValue(l, null))
                        .Select(w =>
                        {
                            var box = place.GetValue(w, null);
                            return new PageText.Word
                            {
                                Text = (string)text.GetValue(w, null),
                                X = side(box, "X"),
                                Y = side(box, "Y"),
                                Width = side(box, "Width"),
                                Height = side(box, "Height"),
                            };
                        })
                        .ToArray()
                )
                .ToList(),
        };
    }

    // How many different common words occur? Text that is upside down gives almost none
    static readonly HashSet<string> Common = new HashSet<string>(
        (
            "der die das den dem des und oder in im von vom zu zum zur mit für auf ist sind war wird werden nicht ein eine einer eines einem einen als auch an am bei beim bis nach aus um über unter durch sich sie ihr ihre ihren ihrer wir uns unser unsere ich haben hat sowie wenn dass nur noch kann können bitte sehr geehrte geehrter damen herren herr frau freundlichen grüßen datum seite rechnung betrag summe euro eur nummer straße telefon gmbh konto iban bank vertrag betreff kunde kundennummer jahr monat tag januar februar märz april mai juni juli august september oktober november dezember gesamt preis menge anlage name anschrift "
            + "the and of to for with from this that your you our are is date page invoice amount total number have has been will please dear sincerely regards we our not by at or as on if any statement account payment due per tax address january february march may june july october december"
        ).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)
    );

    public static int Readable(string text)
    {
        return Regex
            .Matches((text ?? "").ToLower(), @"\p{L}{2,}")
            .Cast<Match>()
            .Select(m => m.Value)
            .Distinct()
            .Count(Common.Contains);
    }

    static readonly CultureInfo De = CultureInfo.GetCultureInfo("de-DE");
    const RegexOptions I = RegexOptions.IgnoreCase;
    const string Tag =
        @"(\d{1,2}\s?\.\s?(?:\d{1,2}\s?\.|Januar|Februar|März|April|Mai|Juni|Juli|August|September|Oktober|November|Dezember)\s?(?:19|20)\d\d)";

    static DateTime? Time(string t)
    {
        DateTime d;
        t = Regex.Replace(t, @"\s+", "");
        t = Regex.Replace(t, @"(\p{L}+)", " $1 ");
        return
            DateTime.TryParseExact(t, new[] { "d.M.yyyy", "d. MMMM yyyy" }, De, DateTimeStyles.None, out d)
            && d <= DateTime.Today.AddDays(31)
            ? d
            : (DateTime?)null;
    }

    // The birthday often stands in a table, far from its heading: whoever gets letters is at least 14 years older than the letter.
    // On payslips the date beside it is the one of joining the company
    static bool AboutThePerson(DateTime d, string t, int start)
    {
        bool payslip = ToEmployee.IsMatch(t);
        if (!payslip && !Regex.IsMatch(t, @"\bgeb(?:urts|oren|\b)", I))
            return false;
        Func<string, int[]> years = x =>
            Regex
                .Matches(x, @"(?<!\d)(?:19|20)\d\d(?!\d)")
                .Cast<Match>()
                .Select(m => int.Parse(m.Value))
                .Where(y => y <= DateTime.Today.Year)
                .ToArray();
        int old = years(t).DefaultIfEmpty(d.Year).Max() - 14;
        if (d.Year <= old || !payslip)
            return d.Year <= old;
        int from = t.LastIndexOf('\n', start) + 1;
        int to = t.IndexOf('\n', start);
        return years(t.Substring(from, (to < 0 ? t.Length : to) - from)).Any(y => y <= old);
    }

    // earliest: what is before it does not count, for example when somebody joined the company
    static DateTime? LetterDate(string t, DateTime? earliest = null)
    {
        Func<DateTime?, Group, bool> fits = (d, g) =>
            d != null && (earliest == null || d >= earliest) && !AboutThePerson(d.Value, t, g.Index);
        foreach (
            var pattern in new[]
            {
                @"\b(?:Datum(?:\s+der\s+Abrechnung)?|Rechnungsdatum|erstellt\s+am|Ausstellungsdatum)\s*:?\s*" + Tag,
                @"\p{L}{3,}\s*,\s*(?:den\s+)?" + Tag,
                @"(?:^|\n)\s*(?:den\s+)?" + Tag + @"\s*(?:\n|$)",
            }
        )
        foreach (Match m in Regex.Matches(t, pattern, I))
        {
            var d = Time(m.Groups[1].Value);
            if (fits(d, m.Groups[1]))
                return d;
        }
        foreach (Match m in Regex.Matches(t, Tag, I))
        { // any date, but no periods, deadlines or birthdays
            string previous = t.Substring(Math.Max(0, m.Index - 25), Math.Min(25, m.Index));
            if (
                Regex.IsMatch(previous, @"(vom|von|bis|zum|ab|seit|geb\w*|-|–)\W*$", I)
                || Regex.IsMatch(t.Substring(m.Index + m.Length), @"^\s*(bis|-|–)", I)
            )
                continue;
            var d = Time(m.Groups[1].Value);
            if (fits(d, m.Groups[1]))
                return d;
        }
        return null;
    }

    // The text recognition confuses these: "Mu1ler" for "Muller". Only in longer names, in short ones too much would fit
    static string Similar(string word, bool longName)
    {
        return !longName
            ? Regex.Escape(word)
            : string.Concat(
                word.Select(c =>
                    "1lI|".IndexOf(c) >= 0 ? "[1lI|]"
                    : "0oO".IndexOf(c) >= 0 ? "[0o]"
                    : Regex.Escape(c.ToString())
                )
            );
    }

    static bool Contains(string t, string name)
    {
        var w = Regex.Matches(name, @"[\p{L}\d]+").Cast<Match>().Select(m => m.Value).ToArray();
        return w.Length > 0
            && string.Concat(w).Length > 2
            && Regex.IsMatch(
                t,
                @"(?<![\p{L}\d])"
                    + string.Join(@"[^\p{L}\d]{1,4}", w.Select(x => Similar(x, string.Concat(w).Length > 4)))
                    + @"(?![\p{L}\d])",
                I
            );
    }

    static string Present(IEnumerable<string> l, string n)
    {
        return n == "" ? "" : l.FirstOrDefault(x => string.Equals(x, n, StringComparison.CurrentCultureIgnoreCase)) ?? "";
    }

    // For rules: the English name, or what it is called in German
    static string PresentInBoth(IEnumerable<string> l, string n)
    {
        string present = Present(l, n);
        return present != "" ? present : Present(l, EnglishLetters.GermanName(n));
    }

    // The longest name in the letter, but rather not the one it is addressed to: whoever keeps their own name
    // as a correspondent would otherwise be the sender of every letter
    // Comes from everybody: what was chosen last says nothing about the next one
    static readonly string[] FromAnybody =
    {
        "Rechnung",
        "Mahnung",
        "Angebot",
        "Bescheid",
        "Kündigung",
        "Garantie",
        "Kaufvertrag",
        "Urkunde",
        "Zeugnis",
        "Invoice",
        "Receipt",
        "Quote",
        "Contract",
        "Payment reminder",
        "Credit note",
        "Termination",
        "Warranty",
        "Purchase agreement",
        "Certificate",
    };

    // Is it worth remembering who a letter of this kind was from? Only kinds from rules: a subject is different every time
    public bool CanLearn(string text, string correspondent)
    {
        return correspondent != ""
            && Art != ""
            && Regeln.Any(x => x.Art == Art)
            && !FromAnybody.Contains(Art, StringComparer.CurrentCultureIgnoreCase)
            && !IsRecipient(text, correspondent, new[] { correspondent });
    }

    // Only if it was always the same one
    static string FromBefore(Presets presets, string kind, IEnumerable<string> correspondents)
    {
        var fitting = (presets.Gemerkt ?? new Remembered.Learned[0])
            .Where(x => string.Equals(x.Art, kind, StringComparison.CurrentCultureIgnoreCase))
            .ToArray();
        return fitting.Length == 1 ? Present(correspondents, fitting[0].Korrespondent) : "";
    }

    static string Sender(string text, string[] names)
    {
        if (NeverFromRecipient(text)) // better nobody than the recipient; in a letter one wrote oneself it is the right one
            names = names.Where(k => !IsRecipient(text, k, names)).ToArray();
        return names.OrderBy(k => IsRecipient(text, k, names)).ThenByDescending(k => k.Length).FirstOrDefault() ?? "";
    }

    // From the employer: the name above the address is always the recipient, even if nobody else was found
    static readonly Regex ToEmployee = new Regex(
        @"(?:gehalts|lohn|entgelt|verdienst|bezüge)abrechnung|abrechnung\s+der\s+brutto|lohnsteuerbescheinigung|meldebescheinigung|meldung\s+zur\s+sozialversicherung",
        I
    );

    // A notice comes from an authority, unless one objects to it oneself
    static bool NeverFromRecipient(string text)
    {
        return ToEmployee.IsMatch(text)
            || Regex.IsMatch(text, @"\b\p{L}*bescheid(?:es|s)?\b", I)
                && !Regex.IsMatch(text, @"(?:^|\n)[^\S\n]*(?:(?:Betreff|Betr\.)\W*)?(?:Einspruch|Widerspruch)\b", I);
    }

    // "Herrn und Frau", below it "Max und Erika Muster": all words of the name are in the address.
    // Lines below only count if the first one has no name yet, otherwise it could be a contact with the authority below
    static bool InAddress(string text, string name)
    {
        var words = Regex.Matches(name, @"[\p{L}\d]+").Cast<Match>().Select(m => m.Value).ToArray();
        const string Who = @"(?:Herrn?|Frau|Eheleuten?|Familie)";
        return words.Length > 1
            && Regex
                .Matches(
                    text,
                    @"(?:^|\n)[^\S\n]*(?:An\s+)?"
                        + Who
                        + @"(?:[^\S\n]+(?:und|u\.|&|\+)[^\S\n]+"
                        + Who
                        + @")?(?:[^\S\n]+([^\n\d]+)|[^\S\n]*((?:\n[^\n\d]+(?=\n|$)){1,2}))",
                    I
                )
                .Cast<Match>()
                .Any(m => words.All(x => Contains(m.Groups[1].Value + m.Groups[2].Value, x)));
    }

    // "Herrn Max Muster", or the name on a line of its own above street and town, with another name before it.
    // Without one before it, it could be the letterhead, except in letters from the employer
    static bool IsRecipient(string text, string name, string[] names)
    {
        string words = Words(name);
        if (Regex.IsMatch(text, @"\b(?:Herrn?|Frau)\s+(?:(?:Dr|Prof|Dipl)\S*\s+)*" + words + @"(?!\w)", I))
            return true;
        if (InAddress(text, name))
            return true;
        // A company is not an employee, even if its address is on the payslip as well
        bool toEmployee = NeverFromRecipient(text);
        if (toEmployee && Regex.IsMatch(name, @"\b(?:g?mbH|AG|KG|KGaA|OHG|GbR|UG|SE|eG|e\.?\s?V|Ltd|Inc|Co)\b", I))
            return false;
        // There the street is enough, the postcode may be misread
        if (
            toEmployee
            && Regex.IsMatch(
                text,
                @"(?:^|\n)[^\S\n]*" + words + @"[^\S\n]*\n[^\S\n]*\p{L}[^\n\d]{2,}\d{1,3}\s?\p{L}?[^\S\n]*(?:\n|$)",
                I
            )
        )
            return true;
        var address = Regex.Match(
            text,
            @"(?:^|\n)[^\S\n]*" + words + @"[^\S\n]*\n(?:[^\n]*\n){1,2}?[^\S\n]*(?:D\s?-\s?)?\d{5}\s+\p{L}",
            I
        );
        return address.Success && (toEmployee || names.Any(k => k != name && Contains(text.Substring(0, address.Index), k)));
    }

    static string Words(string name)
    {
        var words = Regex.Matches(name, @"[\p{L}\d]+").Cast<Match>().Select(m => m.Value).ToArray();
        return string.Join(@"[^\p{L}\d\n]{1,4}", words.Select(x => Similar(x, string.Concat(words).Length > 4)));
    }

    static readonly Regex IncomeTax = new Regex(
        @"\büber\s+" + string.Join(@"\s?", "Einkommensteuer".Select(c => c.ToString())) + @"(?!\p{L})",
        I
    );

    // What the letter is about in its own words, if no rule knows it: the subject, otherwise the line above "Sehr geehrte ..."
    static string Heading(string text, string subject)
    {
        string line = subject;
        if (line == "")
        {
            var m = Regex.Match(text, @"(?:^|\n)([^\n]+)\n+\s*(?:Sehr geehrte|Guten Tag|Hallo|Liebe[rs]?\s|Dear\s)", I);
            line = m.Success ? m.Groups[1].Value : "";
        }
        line = Regex.Replace(line.Split('\n')[0], @"\s+", " ").Trim(' ', ':', '.', ',', '-');
        bool address = Regex.IsMatch(
            line,
            @"^\d{5}\s|@|www\.|\b\p{L}*(?:nummer|Nr|Tel|Telefon|Fax|Datum|Date|IBAN|Zeichen|Seite|Page)\b|\bPhone\b|^(?:Herrn?|Frau|Mrs?|Ms)\b|(?:str\.|straße|weg|platz|street|road)\s*\d|"
                + Tag,
            I
        );
        if (address || line.Count(char.IsLetter) < 5)
            return "";
        if (line.Length <= 60)
            return line;
        int end = line.LastIndexOf(' ', 60);
        return line.Substring(0, end > 20 ? end : 60).TrimEnd(' ', ',', '-');
    }

    static string ExistingOrNew(IEnumerable<string> l, string n)
    {
        string present = Present(l, n);
        return present != "" ? present : n;
    }

    // Lists from Paperless (empty if not connected): only existing ones are suggested
    public static Suggestion Make(
        IList<string> pages,
        IEnumerable<string> correspondent,
        IEnumerable<string> types,
        IEnumerable<string> tags
    )
    {
        return Make(pages, correspondent, types, tags, new Presets(), pages.Count, "", false);
    }

    // pages: what is already read, pageCount: all pages of the document. Fixed values may not exist in Paperless yet,
    // then the usual question comes when sending. withoutPaperless: correspondent and type from rules are only in the name
    public static Suggestion Make(
        IList<string> pages,
        IEnumerable<string> correspondent,
        IEnumerable<string> types,
        IEnumerable<string> tags,
        Presets presets,
        int pageCount,
        string scanTag,
        bool withoutPaperless,
        string[] fromTo = null
    )
    {
        var v = new Suggestion();
        var defaults = presets.Vorgaben;
        string first = pages.FirstOrDefault(x => !string.IsNullOrWhiteSpace(x)) ?? "";
        string everything = string.Join("\n", pages);
        bool english = EnglishLetters.Is(everything);
        var b = Regex.Match(
            first,
            english ? @"\b(?:Subject|Regarding|Re)\s*:\s*(.{4,80})" : @"\b(?:Betreff|Betr\.)\s*:?\s*(.{4,80})",
            I
        );
        string subject = b.Success ? b.Groups[1].Value.Trim() : "";

        // All matching own rules apply, with several values the upper one counts. Of the built-in ones only one matches, first in the subject
        v.Regeln = defaults.Eigene.Where(x => x.Fits(first)).ToList();
        var kind = v.Regeln.FirstOrDefault(x => x.Art != "");
        if (kind == null)
        {
            var builtInRules = defaults.CurrentBuiltIn();
            // whoever deleted all built-in rules does not want the English ones either
            if (english && builtInRules.Length > 0)
                builtInRules = EnglishLetters.Rules.Concat(builtInRules).ToArray();
            kind = builtInRules.FirstOrDefault(x => x.Fits(subject)) ?? builtInRules.FirstOrDefault(x => x.Fits(first));
            // The heading of the tax office is widely spaced and has several lines: "über", "E i n k o m m e n s t e u e r,"
            if (kind != null && kind.Art == "Bescheid" && IncomeTax.IsMatch(first))
                kind = builtInRules.FirstOrDefault(x => x.Art == "Einkommensteuerbescheid") ?? kind;
            if (kind != null)
                v.Regeln.Add(kind);
        }
        v.Art = kind != null ? kind.Art : Heading(first, subject);
        v.Ersatz = v.Regeln.Select(x => x.Ersatz).FirstOrDefault(x => !string.IsNullOrEmpty(x));
        v.RegelTitel = v.Regeln.Select(x => x.Titel).FirstOrDefault(x => !string.IsNullOrEmpty(x));
        if (english)
        {
            bool monthFirst = EnglishLetters.MonthFirst(everything, CultureInfo.CurrentCulture);
            first = EnglishLetters.DatesAsGerman(first, monthFirst);
            everything = EnglishLetters.DatesAsGerman(everything, monthFirst);
            subject = EnglishLetters.DatesAsGerman(subject, monthFirst);
        }

        if (defaults.KorrespondentArt == Defaults.Fixed)
            v.Korrespondent = ExistingOrNew(correspondent, defaults.Korrespondent);
        else if (defaults.KorrespondentArt != Defaults.Empty)
            v.Korrespondent =
                v.Regeln.Select(x => Present(correspondent, x.Korrespondent)).FirstOrDefault(x => x != "") ?? Sender(
                    first,
                    correspondent.Where(k => Contains(first, k)).ToArray()
                );
        if (v.Korrespondent == "" && defaults.KorrespondentArt == Defaults.Text && kind != null)
            v.Korrespondent = FromBefore(presets, v.Art, correspondent);
        if (defaults.TypArt == Defaults.Fixed)
            v.Typ = ExistingOrNew(types, defaults.Typ);
        else if (defaults.TypArt != Defaults.Empty)
            v.Typ = v.Regeln.Select(x => PresentInBoth(types, x.Typ)).FirstOrDefault(x => x != "") ?? "";
        var fromText =
            defaults.TagsArt == Defaults.Empty
                ? new string[0]
                : v.Regeln.SelectMany(x => x.Tags).Select(x => PresentInBoth(tags, x));
        v.Tags = fromText
            .Concat(defaults.TagsImmer.Select(x => ExistingOrNew(tags, x)))
            .Where(x => x != "")
            .Distinct(StringComparer.CurrentCultureIgnoreCase)
            .ToList();

        if (presets.Datum == Presets.DateScan)
            v.Datum = scanTag;
        else if (presets.Datum != Presets.DateEmpty)
        {
            var d = LetterDate(first);
            if (d != null)
                v.Datum = d.Value.ToString("dd.MM.yyyy");
        }
        if (kind != null && Regex.IsMatch(v.Art, "abrechnung|bescheid|bescheinigung", I))
        {
            var j = Regex.Match(subject, @"\b((?:19|20)\d\d)\b");
            if (!j.Success)
                j = Regex.Match(everything, @"0?1\.\s?0?1\.\s?((?:19|20)\d\d)\s*(?:bis|-|–)", I);
            if (!j.Success)
                j = Regex.Match(everything, kind.Pattern() + @"\s+(?:für\s+)?((?:19|20)\d\d)\b", I);
            if (j.Success)
                v.Zeitraum = j.Groups[1].Value;
        }
        if (kind != null)
        {
            var exact = global::Period.Read(first, everything, subject, kind);
            v.ZeitraumJahr = exact.Item1;
            v.ZeitraumMonat = exact.Item2;
            // A payslip is never from long before its month. Some have no date at all, then the last day of the month or year counts
            if (presets.Datum == Presets.DateText && v.ZeitraumJahr != "" && ToEmployee.IsMatch(first))
            {
                int month = v.ZeitraumMonat == "" ? 1 : int.Parse(v.ZeitraumMonat);
                var date = LetterDate(first, new DateTime(int.Parse(v.ZeitraumJahr), month, 1).AddDays(-31));
                if (date == null)
                    date = new DateTime(int.Parse(v.ZeitraumJahr), v.ZeitraumMonat == "" ? 12 : month, 1)
                        .AddMonths(1)
                        .AddDays(-1);
                if (date > DateTime.Today.AddDays(31))
                    date = null;
                v.Datum = date == null ? "" : date.Value.ToString("dd.MM.yyyy");
            }
        }
        if (english && kind != null && Regex.IsMatch(v.Art, "statement|assessment", I))
            v.Zeitraum = v.ZeitraumJahr;
        // only for the flat: otherwise "EG links" from the postal address would get into the name
        if (kind != null && kind.Tags.Contains("Wohnung"))
        {
            var l = Regex.Match(everything, @"\b((?:\d\.\s?)?(?:EG|OG|DG|UG))\s+(links|rechts|mitte)\b", I);
            if (l.Success)
                v.Lage = l.Groups[1].Value.ToUpper() + " " + De.TextInfo.ToTitleCase(l.Groups[2].Value.ToLower());
        }
        string sender = v.Korrespondent;
        string type = v.Typ;
        if (withoutPaperless)
        {
            if (defaults.KorrespondentArt == Defaults.Text)
                sender = v.Regeln.Select(x => x.Korrespondent).FirstOrDefault(x => x != "") ?? "";
            if (defaults.TypArt == Defaults.Text)
                type = v.Regeln.Select(x => x.Typ).FirstOrDefault(x => x != "") ?? "";
        }
        v.Name = presets.NameFor(v.Datum, sender, type, v, pageCount, fromTo);
        return v;
    }
}
