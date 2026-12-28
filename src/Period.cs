// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// Which month or year a letter is for. Not certain = empty, never guessed. Usable without a window
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

public static class Period
{
    class Hit
    {
        public string Year; // null = spans two years
        public string Month = ""; // empty = longer than a month
        public bool YearOnly; // only "2023", no date with it
        public bool Days; // from one day to another
        public int Start;
        public int End;

        public string Value
        {
            get { return Year + "-" + Month; }
        }
    }

    const RegexOptions I = RegexOptions.IgnoreCase;
    const string J = @"((?:19|20)\d\d)";
    const string M = "(Januar|Februar|März|Maerz|April|Mai|Juni|Juli|August|September|Oktober|November|Dezember)";
    const string Z = @"(0[1-9]|1[0-2])";
    const string Until = @"\s*(?:bis(?:\s+zum)?|-|–|—)\s*";

    // 01.01.2025 bis 31.01.2025, also without the first year
    static readonly Regex Days = new Regex(
        @"(?<!\d)(\d{1,2})\s?\.\s?(\d{1,2})\s?\.\s?((?:19|20)?\d\d(?!\s?\.))?"
            + Until
            + @"(\d{1,2})\s?\.\s?(\d{1,2})\s?\.\s?((?:19|20)\d\d|\d\d)(?!\d)",
        I
    );

    // 1. Januar bis 31. Januar 2025
    static readonly Regex DayWord = new Regex(
        @"(?<!\d)(\d{1,2})\s?\.\s?(?:" + M + @"\s?)?" + J + "?" + Until + @"(\d{1,2})\s?\.\s?" + M + @"\s?" + J,
        I
    );
    static readonly Regex Months = new Regex(@"\b" + M + @"(?:\s+" + J + ")?" + Until + M + @"\s+" + J, I);
    static readonly Regex MonthsNumeric = new Regex(
        @"(?<![\d/.,-]\s?)" + Z + @"\s?[/.]\s?" + J + Until + Z + @"\s?[/.]\s?" + J,
        I
    );
    static readonly Regex Date = new Regex(@"(?<!\d)\d{1,2}\s?\.?\s?(?:\d{1,2}\s?\.|" + M + @")\s?(?:19|20)\d\d", I);
    static readonly Regex Month = new Regex(@"\b" + M + @"\s+" + J + @"(?!\d)", I);
    static readonly Regex MonthNumeric = new Regex(@"(?<![\d/.,-]\s?)" + Z + @"\s?[/.]\s?" + J + @"(?!\d|\s?[/.-]\s?\d)", I);
    static readonly Regex Year = new Regex(@"(?<![\d/.,-]\s?)" + J + @"(?!\d|\s?[/.-]\s?\d)", I);

    // With this before it, it means something else: invoice number, revision of a form, start or deadline
    static readonly Regex Different = new Regex(
        @"(?:nummer|\b(?:Nr|No|Stand|gültig|ab|seit|bis|zum|fällig|Ausgabe|Version|Druck))\W*$",
        I
    );
    static readonly Regex Later = new Regex(@"nächst|vorig|letzte|bisher|voraussichtlich|künftig", I);

    // What may stand between the word and the period: "Abrechnung für den Monat Januar 2025"
    static readonly Regex Between = new Regex(
        @"^(?:[\s:,.()–-]|\b(?:für|vom|von|über|des|der|den|das|dem|im|Monats?|Zeitraum|Zeit|Jahr(?:es)?|Kalenderjahr|(?:Nr\.?|Nummer)\s*[\d/]+)\b)*$",
        I
    );
    static readonly Regex Named = new Regex(@"\b\p{L}*(?:zeitraum|monat|periode)\b", I);

    // Kinds in English that belong to a period. Their dates already come rewritten, see EnglishLetters
    const string English = "invoice|utility bill|statement|payslip|property tax|tax assessment";

    static int MonthNumber(string name)
    {
        string[] start = { "jan", "feb", "mär", "apr", "mai", "jun", "jul", "aug", "sep", "okt", "nov", "dez" };
        return Array.IndexOf(start, name.ToLowerInvariant().Replace("ae", "ä").Substring(0, 3)) + 1;
    }

    static DateTime? Tag(int year, int month, int tag)
    {
        return month < 1 || month > 12 || tag < 1 || tag > DateTime.DaysInMonth(year, month)
            ? (DateTime?)null
            : new DateTime(year, month, tag);
    }

    static Hit Span(DateTime? origin, DateTime? until)
    {
        if (origin == null || until == null || origin > until)
            return null;
        bool sameYear = origin.Value.Year == until.Value.Year;
        return new Hit
        {
            Days = true,
            Year = sameYear ? origin.Value.Year.ToString() : null,
            Month = sameYear && origin.Value.Month == until.Value.Month ? origin.Value.Month.ToString("00") : "",
        };
    }

    static Hit MonthSpan(int yearFrom, int origin, int yearTo, int until)
    {
        var f = Span(new DateTime(yearFrom, origin, 1), new DateTime(yearTo, until, 1));
        if (f != null)
            f.Days = false;
        return f;
    }

    static int Figure(Match m, int group, int otherwise = 0)
    {
        return m.Groups[group].Success ? int.Parse(m.Groups[group].Value) : otherwise;
    }

    static int FourDigits(int year)
    {
        return year < 100 ? 2000 + year : year;
    }

    // Everything that looks like a period. The date of a single day does not count
    static List<Hit> Find(string text, bool alsoYears)
    {
        var all = new List<Hit>();
        Action<Regex, Func<Match, Hit>> searching = (regex, toRead) =>
        {
            foreach (Match m in regex.Matches(text))
            {
                var f = toRead(m);
                if (f == null || Different.IsMatch(text.Substring(Math.Max(0, m.Index - 30), Math.Min(30, m.Index))))
                    continue;
                f.Start = m.Index;
                f.End = m.Index + m.Length;
                all.Add(f);
            }
            // otherwise the next pattern would find a part of it again
            text = regex.Replace(text, m => new string('\u00a0', m.Length));
        };
        searching(
            Days,
            m =>
            {
                int until = FourDigits(Figure(m, 6));
                return Span(
                    Tag(FourDigits(Figure(m, 3, until)), Figure(m, 2), Figure(m, 1)),
                    Tag(until, Figure(m, 5), Figure(m, 4))
                );
            }
        );
        searching(
            DayWord,
            m =>
            {
                int until = Figure(m, 6);
                int month = MonthNumber(m.Groups[5].Value);
                int firstMonth = m.Groups[2].Success ? MonthNumber(m.Groups[2].Value) : month;
                return Span(Tag(Figure(m, 3, until), firstMonth, Figure(m, 1)), Tag(until, month, Figure(m, 4)));
            }
        );
        searching(
            Months,
            m =>
                MonthSpan(
                    Figure(m, 2, Figure(m, 4)),
                    MonthNumber(m.Groups[1].Value),
                    Figure(m, 4),
                    MonthNumber(m.Groups[3].Value)
                )
        );
        searching(MonthsNumeric, m => MonthSpan(Figure(m, 2), Figure(m, 1), Figure(m, 4), Figure(m, 3)));
        searching(Date, m => null);
        searching(Month, m => new Hit { Year = m.Groups[2].Value, Month = MonthNumber(m.Groups[1].Value).ToString("00") });
        searching(MonthNumeric, m => new Hit { Year = m.Groups[2].Value, Month = m.Groups[1].Value });
        if (alsoYears)
            searching(Year, m => new Hit { Year = m.Groups[1].Value, YearOnly = true });
        return all;
    }

    // What comes right after a word, if need be in the next line
    static IEnumerable<Hit> After(string text, Regex word, bool alsoYears)
    {
        foreach (Match m in word.Matches(text))
        {
            int start = text.LastIndexOf('\n', m.Index) + 1;
            int end = m.Index + m.Length;
            for (int lines = 0; lines < 2 && end < text.Length; lines++)
            {
                int wrap = text.IndexOf('\n', end + (lines == 0 ? 0 : 1));
                end = wrap < 0 ? text.Length : wrap;
            }
            string piece = text.Substring(start, end - start);
            int atEnd = m.Index + m.Length - start;
            if (Later.IsMatch(piece.Substring(0, atEnd)))
                continue;
            foreach (var f in Find(piece, alsoYears))
                if (f.Start < atEnd ? f.End > m.Index - start : Between.IsMatch(piece.Substring(atEnd, f.Start - atEnd)))
                    yield return f;
        }
    }

    static readonly string[] MonthNames =
    {
        "Januar",
        "Februar",
        "März",
        "April",
        "Mai",
        "Juni",
        "Juli",
        "August",
        "September",
        "Oktober",
        "November",
        "Dezember",
    };

    // Up to three pieces: the text recognition tears words apart if the letters are far from each other
    const string Pieces = @"(\p{L}[^\s]{0,9}(?:[^\S\n][^\s]{1,9}){0,2}?)";
    const string YearBehind = @"\s+(?<year>(?:19|20)\d\d)";
    const string For = @"f\S{1,3}";

    // "Gehaltsabrechnung fur Au qust 2025", or "für August 2025" on a line of its own: the month may be torn apart or slightly misread.
    // Only there, and only if exactly one month fits
    static string RepairMonth(string text, Rule kind)
    {
        if (!Regex.IsMatch(kind.Art, "abrechnung", I))
            return text;
        // "Gehaltsabrechnung 012025" or "01,2025": the dot is easily lost. "5.2025" only with it, otherwise it could be a number
        text = Regex.Replace(
            text,
            @"(?<!\p{L})("
                + kind.Pattern()
                + @"[^\S\n]+)(?:(?<month>0[1-9]|1[0-2])[^\S\n]?[.,]?|(?<month>[1-9])[^\S\n]?[.,/])[^\S\n]?(?<year>(?:19|20)\d\d)(?=[^\S\n]*(?:\r?\n|$))",
            m =>
                int.Parse(m.Groups["year"].Value) > DateTime.Today.Year + 1
                    ? m.Value
                    : m.Groups[1].Value + m.Groups["month"].Value.PadLeft(2, '0') + "/" + m.Groups["year"].Value,
            I
        );
        MatchEvaluator repair = m =>
        {
            string month = MonthFrom(m.Groups[2].Value + (m.Groups["rest"].Success ? m.Groups["rest"].Value : ""));
            return month == null ? m.Value : m.Groups[1].Value + "für " + month + " " + m.Groups["year"].Value;
        };
        text = Regex.Replace(
            text,
            @"(?<!\p{L})(" + kind.Pattern() + @"\W{1,10})(?:" + For + @"\s+)?" + Pieces + YearBehind + @"(?!\d)",
            repair,
            I
        );
        const RegexOptions lines = I | RegexOptions.Multiline;
        text = Regex.Replace(text, @"^([^\S\n]*)" + For + @"[^\S\n]+" + Pieces + YearBehind + @"[^\S\n]*\r?$", repair, lines);
        // "für A", something else, "pril 2025"
        return Regex.Replace(
            text,
            @"^([^\S\n]*)"
                + For
                + @"[^\S\n]+(\p{L}\S{0,8})[^\S\n]*\r?\n(?:[^\n]*\n){0,2}?[^\S\n]*(?<rest>\S{1,9})"
                + YearBehind
                + @"[^\S\n]*\r?$",
            repair,
            lines
        );
    }

    // null = none or not clear
    static string MonthFrom(string pieces)
    {
        string word = Regex.Replace(pieces, @"\W", "").ToLowerInvariant();
        if (word.Length < 3)
            return null;
        var nearest = MonthNames.GroupBy(x => Mistakes(x.ToLowerInvariant(), word)).OrderBy(x => x.Key).First();
        string month = nearest.First();
        return nearest.Count() == 1 && nearest.Key <= (month.Length >= 8 ? 2 : 1) ? month : null;
    }

    // How many letters are different, missing or too many
    static int Mistakes(string a, string b)
    {
        var before = Enumerable.Range(0, b.Length + 1).ToArray();
        for (int i = 1; i <= a.Length; i++)
        {
            var now = new int[b.Length + 1];
            now[0] = i;
            for (int k = 1; k <= b.Length; k++)
                now[k] = Math.Min(Math.Min(before[k], now[k - 1]) + 1, before[k - 1] + (a[i - 1] == b[k - 1] ? 0 : 1));
            before = now;
        }
        return before[b.Length];
    }

    // Item1 = year, Item2 = month; both empty = nothing certain found
    static Tuple<string, string> Decide(ICollection<Hit> all)
    {
        var empty = Tuple.Create("", "");
        var exact = all.Where(x => !x.YearOnly).GroupBy(x => x.Value).Select(x => x.First()).ToArray();
        var years = all.Where(x => x.YearOnly).Select(x => x.Year).Distinct().ToArray();
        if (exact.Length > 1 || years.Length > 1 || exact.Any(x => x.Year == null))
            return empty;
        if (exact.Length == 1)
            return years.All(x => x == exact[0].Year) ? Tuple.Create(exact[0].Year, exact[0].Month) : empty;
        return years.Length == 1 ? Tuple.Create(years[0], "") : empty;
    }

    // What it says beside it counts first: in the subject, after the kind ("Kontoauszug Januar 2025") or after "Abrechnungszeitraum".
    // Otherwise a line of its own or a "01.01.2025 bis 31.01.2025" anywhere, if there is only one
    public static Tuple<string, string> Read(string first, string everything, string subject, Rule kind)
    {
        if (!Regex.IsMatch(kind.Art, "rechnung|bescheid|bescheinigung|auszug|" + English, I))
            return Tuple.Create("", "");
        bool alsoYears = Regex.IsMatch(
            kind.Art,
            "abrechnung|bescheid|bescheinigung|service charge statement|annual statement|pension statement|tax",
            I
        );
        first = RepairMonth(first, kind);
        var named = Find(subject, alsoYears);
        named.AddRange(After(first, new Regex(@"(?<!\p{L})" + kind.Pattern() + @"(?!\p{L})", I), alsoYears));
        named.AddRange(After(everything, Named, alsoYears));
        if (named.Count > 0)
            return Decide(named);
        var otherwise = first
            .Split('\n')
            .SelectMany(z =>
                Find(z, false).Where(f => Between.IsMatch(z.Substring(0, f.Start)) && z.Substring(f.End).Trim() == "")
            )
            .ToList();
        // in a bank statement it could belong to a transaction
        if (!Regex.IsMatch(kind.Art, "auszug|bank statement|card statement", I))
            otherwise.AddRange(Find(everything, false).Where(f => f.Days));
        return Decide(otherwise);
    }
}
