// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// Change many documents at once: name and title from a pattern with placeholders, plus common fields. Usable without a window
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

// Everything that can be entered for a document
public class DocFields
{
    public string Name;
    public string Titel;
    public string Datum;
    public string Korrespondent;
    public string Typ;
    public string[] Tags;
    public bool DatumVonHand;
    public string NameMuster; // see Doc
    public string TitelMuster;
}

public class BulkEdit
{
    public const string NameStays = "{Name}";
    public const string TitleStays = "{Titel}";
    const string Suffix = " ausgelesen";

    // What the document contains right now
    public static readonly string[] Current = { "Name", "Titel", "Datum", "Jahr", "Monat", "Tag", "Korrespondent", "Typ" };

    // Only available from the text, so also without the suffix: this way the patterns from "Vorschläge anpassen" work here, too
    public static readonly string[] OnlyReadOut = { "Art", "Zeitraum", "Zeitraum Jahr", "Zeitraum Monat", "Lage" };
    public static readonly string[] Numbers = { "Nr", "Zähler", "Seiten", "Von", "Bis" };
    public static readonly string[] Placeholders = Current.Concat(OnlyReadOut).Concat(Numbers).ToArray();

    // Patterns are saved with the German names, whatever the language. Shown and typed are the names of the language; English and German always work
    static readonly Dictionary<string, Func<string>> Names = new Dictionary<string, Func<string>>(
        StringComparer.OrdinalIgnoreCase
    )
    {
        { "Name", () => Lang.T("Name") },
        { "Titel", () => Lang.T("Title") },
        { "Datum", () => Lang.T("Date") },
        { "Jahr", () => Lang.T("Year") },
        { "Monat", () => Lang.T("Month") },
        { "Tag", () => Lang.T("Day") },
        { "Korrespondent", () => Lang.T("Correspondent") },
        { "Typ", () => Lang.T("Type") },
        { "Art", () => Lang.T("Kind") },
        { "Zeitraum", () => Lang.T("Period") },
        { "Zeitraum Jahr", () => Lang.T("Period year") },
        { "Zeitraum Monat", () => Lang.T("Period month") },
        { "Lage", () => Lang.T("Location") },
        { "Nr", () => Lang.T("No") },
        { "Zähler", () => Lang.T("Counter") },
        { "Tags", () => Lang.T("Tags") }, // only in the properties of a PDF
        { "Seiten", () => Lang.T("Pages") },
        { "Von", () => Lang.T("From") },
        { "Bis", () => Lang.T("To") },
    };
    static readonly Dictionary<string, string> EnglishNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        { "Title", "Titel" },
        { "Date", "Datum" },
        { "Year", "Jahr" },
        { "Month", "Monat" },
        { "Day", "Tag" },
        { "Correspondent", "Korrespondent" },
        { "Type", "Typ" },
        { "Kind", "Art" },
        { "Period", "Zeitraum" },
        { "Period year", "Zeitraum Jahr" },
        { "Period month", "Zeitraum Monat" },
        { "Location", "Lage" },
        { "No", "Nr" },
        { "Counter", "Zähler" },
        { "Pages", "Seiten" },
        { "From", "Von" },
        { "To", "Bis" },
    };

    static string Each(string pattern, Func<string, string> name)
    {
        return Regex.Replace(pattern, @"\{([^{}]*)\}", m => "{" + name(m.Groups[1].Value) + "}");
    }

    // Name of a placeholder as it is shown
    public static string ShownName(string x)
    {
        Func<string> name;
        string word = WithoutSuffix(x);
        if (!Names.TryGetValue(word, out name))
            return x;
        return IsReadOut(x) ? Lang.T("{0} from text", name()) : name();
    }

    static string SavedName(string x)
    {
        if (Names.ContainsKey(WithoutSuffix(x)))
            return x;
        foreach (string text in new[] { Lang.T("{0} from text", "\n"), "\n from text" })
        {
            int i = text.IndexOf('\n');
            string before = text.Substring(0, i);
            string after = text.Substring(i + 1);
            if (
                x.Length > text.Length - 1
                && x.StartsWith(before, StringComparison.OrdinalIgnoreCase)
                && x.EndsWith(after, StringComparison.OrdinalIgnoreCase)
            )
            {
                string word = SavedWord(x.Substring(i, x.Length - text.Length + 1));
                if (word != null)
                    return ReadOut(word);
            }
        }
        return SavedWord(x) ?? x;
    }

    static string SavedWord(string x)
    {
        string german;
        if (Names.ContainsKey(x))
            return x;
        if (EnglishNames.TryGetValue(x, out german))
            return german;
        return Names
            .Where(y => string.Equals(y.Value(), x, StringComparison.OrdinalIgnoreCase))
            .Select(y => y.Key)
            .FirstOrDefault();
    }

    // A whole pattern for the screen, and back for saving. In German both give back the same
    public static string Shown(string pattern)
    {
        return Each(pattern, ShownName);
    }

    public static string Saved(string pattern)
    {
        return Each(pattern, SavedName);
    }

    // A suggestion only contains {Zähler} itself. It becomes a number when saving or sending, see Editor.GiveNumbers
    static bool IsCounter(string x)
    {
        return string.Equals(SavedWord(x), "Zähler", StringComparison.OrdinalIgnoreCase);
    }

    public static bool HasCounter(string text)
    {
        return In(text).Any(IsCounter);
    }

    public static string WithCounter(string text, string number)
    {
        return Regex.Replace(text, @"\{([^{}]*)\}", m => IsCounter(m.Groups[1].Value) ? number : m.Value);
    }

    // "Name" -> "Name ausgelesen"
    public static string ReadOut(string placeholders)
    {
        return placeholders + Suffix;
    }

    static bool IsReadOut(string x)
    {
        return x.EndsWith(Suffix, StringComparison.OrdinalIgnoreCase);
    }

    static string WithoutSuffix(string x)
    {
        return IsReadOut(x) ? x.Substring(0, x.Length - Suffix.Length) : x;
    }

    public static bool Exists(string x)
    {
        var all = IsReadOut(x) ? Current.Concat(OnlyReadOut) : Placeholders;
        return all.Contains(WithoutSuffix(x), StringComparer.OrdinalIgnoreCase);
    }

    static string[] In(string pattern)
    {
        return Regex.Matches(pattern, @"\{([^{}]*)\}").Cast<Match>().Select(m => m.Groups[1].Value).ToArray();
    }

    static bool Has(string pattern, params string[] placeholders)
    {
        return In(pattern).Any(x => placeholders.Contains(x, StringComparer.OrdinalIgnoreCase));
    }

    public string Name = NameStays;
    public string Title = TitleStays;

    // empty = unchanged
    public string Date = "";
    public string Correspondent = "";
    public string Type = "";
    public List<string> TagsToAdd = new List<string>();
    public List<string> TagsToRemove = new List<string>();

    // The next free value of {Zähler} and how many digits it has at least, for the preview. Numbers are only given out when changing
    public int Counter = 1;
    public int Digits = 1;
    public Remembered.Counter CounterByHand; // the user changed it, otherwise null
    public int CounterSeen; // what it showed, 0 = could not be read

    // If the pattern is the same as in the settings, the result is the same, too; see Presets.NameGenau
    public Presets Default;

    // Read again: for each document one suggestion as it would come fresh from the text. null = do not read again
    public Dictionary<Doc, Doc> Fresh;

    public bool Empty
    {
        get
        {
            return Fresh == null
                && !NewName
                && !NewTitle
                && Date.Trim() == ""
                && Correspondent.Trim() == ""
                && Type.Trim() == ""
                && TagsToAdd.Count == 0
                && TagsToRemove.Count == 0;
        }
    }
    bool NewName
    {
        get { return Name.Trim() != "" && Name.Trim() != NameStays; }
    }
    bool NewTitle
    {
        get { return Title.Trim() != "" && Title.Trim() != TitleStays; }
    }
    public bool UsesCounter
    {
        get { return Has(Name + " " + Title, "Zähler"); }
    }

    // Does the result need the recognized text?
    public bool UsesReadOut
    {
        get { return Fresh != null || In(Name + " " + Title).Any(x => IsReadOut(x) || Has("{" + x + "}", OnlyReadOut)); }
    }

    // What is wrong, otherwise null
    public string Error
    {
        get
        {
            var wrong = In(Name + " " + Title).FirstOrDefault(x => !Exists(x));
            if (wrong != null)
                return Lang.T("The placeholder {0} does not exist.", Shown("{" + wrong + "}"));
            return FileNames.DateIso(Date) == null
                ? Lang.T("Please enter the date as YYYY-MM-DD, for example 2024-12-16.")
                : null;
        }
    }

    // What the document looks like afterwards; d itself stays unchanged. nr counts from 1
    public DocFields For(Doc d, int number, int origin)
    {
        var same = StringComparer.CurrentCultureIgnoreCase;
        if (Fresh != null)
            d = Fresh[d];
        var fresh = d.Fields;
        if (Date.Trim() != "")
        {
            fresh.Datum = DateTime.Parse(FileNames.DateIso(Date)).ToString("dd.MM.yyyy");
            fresh.DatumVonHand = true;
        }
        if (Correspondent.Trim() != "")
            fresh.Korrespondent = Correspondent.Trim();
        if (Type.Trim() != "")
            fresh.Typ = Type.Trim();
        fresh.Tags = fresh.Tags.Where(x => !TagsToRemove.Contains(x, same)).Concat(TagsToAdd).Distinct(same).ToArray();

        Func<string, bool, string> value = (x, exact) => Value(x, d, fresh, number, origin, exact);
        if (NewName)
        {
            string name = Insert(Name, x => value(x, NameExact), 120);
            if (name != "")
                fresh.Name = name;
            fresh.NameMuster = Track(Name, fresh.Name);
            string date = FileNames.DateFrom(fresh.Name);
            if (date != "" && !fresh.DatumVonHand)
                fresh.Datum = date; // as when typing
        }
        if (NewTitle)
        {
            string title = Insert(TitlePattern(d), x => value(x, TitleExact), 128);
            if (title != "")
            {
                fresh.Titel = title == FileNames.AutomaticTitle(d, fresh, "") ? "" : title;
                fresh.TitelMuster = Track(Title, title);
            }
        }
        return fresh;
    }

    // With the pattern for all, a rule with a title of its own counts, just as for new documents
    string TitlePattern(Doc d)
    {
        string own = d.LastSuggestion.RegelTitel;
        return Default != null && Title.Trim() == Default.Titel && own != null ? own : Title;
    }

    // Was no period read, and is one from the date used instead?
    public bool PeriodFromDate(Doc d, DocFields fresh)
    {
        var q = Fresh == null ? d : Fresh[d];
        return In((NewName ? Name : "") + " " + (NewTitle ? TitlePattern(q) : ""))
            .Any(x =>
                WithoutSuffix(x).StartsWith("Zeitraum", StringComparison.OrdinalIgnoreCase)
                && q.LastSuggestion.PeriodFromDate(IsReadOut(x) ? q.LastSuggestion.Datum : fresh.Datum)
            );
    }

    bool NameExact
    {
        get { return Default == null || Name.Trim() != Default.Name || Default.NameGenau; }
    }
    bool TitleExact
    {
        get { return Default == null || Title.Trim() != Default.Titel || Default.TitelGenau; }
    }

    // Value of a placeholder. fresh = what the document contains after the change; date, correspondent and type come from there
    string Value(string placeholders, Doc d, DocFields fresh, int number, int origin, bool exact)
    {
        string x = WithoutSuffix(placeholders).ToLower();
        bool read = IsReadOut(placeholders);
        var v = d.LastSuggestion;
        string date = read ? v.Datum : fresh.Datum;
        switch (x)
        {
            case "name":
                return FileNames.WithoutPdf(read ? v.Name : d.Name);
            case "titel":
                return read ? FileNames.TitleReadOut(d) : FileNames.TitleOf(d, "");
            case "datum":
            case "jahr":
            case "monat":
            case "tag":
                string iso = FileNames.DateIso(date) ?? "";
                return iso == "" || x == "datum" ? iso
                    : x == "jahr" ? iso.Substring(0, 4)
                    : x == "tag" ? iso.Substring(8, 2)
                    : iso.Substring(5, 2);
            case "korrespondent":
                return read ? v.Korrespondent : fresh.Korrespondent;
            case "typ":
                return read ? v.Typ : fresh.Typ;
            case "art":
                return v.Art;
            case "zeitraum":
                return exact ? v.PeriodExact(date) : v.Zeitraum;
            case "zeitraum jahr":
                return v.Period(date)[0];
            case "zeitraum monat":
                return v.Period(date)[1];
            case "lage":
                return v.Lage;
            case "seiten":
                return d.Visible.Length.ToString();
            case "von":
                return d.FromTo()[0];
            case "bis":
                return d.FromTo()[1];
            case "nr":
                return number.ToString().PadLeft(origin.ToString().Length, '0');
            case "zähler":
                return ((long)Counter + number - 1).ToString().PadLeft(Digits, '0');
        }
        return "";
    }

    // The current value, for the tooltips
    public string Value(string placeholders, Doc d, int number, int origin)
    {
        return Value(placeholders, Fresh == null ? d : Fresh[d], (Fresh == null ? d : Fresh[d]).Fields, number, origin, true);
    }

    // Placeholders in the patterns that are empty for this document. fresh: from For
    public IEnumerable<string> Missing(Doc d, DocFields fresh, int number, int origin)
    {
        var q = Fresh == null ? d : Fresh[d];
        return In((NewName ? Name : "") + " " + (NewTitle ? TitlePattern(q) : ""))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Where(x => string.IsNullOrWhiteSpace(Value(x, q, fresh, number, origin, true)));
    }

    public string TitleAfterwards(Doc d, DocFields f)
    {
        return f.Titel != "" ? f.Titel : FileNames.AutomaticTitle(Fresh == null ? d : Fresh[d], f, "");
    }

    // How a name came about. If it is changed differently later, this no longer matches
    static string Track(string pattern, string result)
    {
        return pattern.Trim() + "\n" + result;
    }

    // Already changed once with the same pattern, and doing it again would give something else: "Contract 1" would become "Contract 1 1"
    public bool Duplicate(Doc d, DocFields fresh)
    {
        if (Fresh != null)
            return false;
        Func<string, bool> dependsOn = m => Has(m, "Name", "Titel", "Zähler");
        bool name = NewName && dependsOn(Name) && d.NamePattern == Track(Name, d.Name);
        bool title = NewTitle && dependsOn(Title) && d.TitlePattern == Track(Title, FileNames.TitleOf(d, ""));
        return name && fresh.Name != d.Name || title && fresh.Titel != d.Title;
    }

    // Pattern for "Vorschläge anpassen": there everything is read from the text
    public static string AsSuggestion(string pattern, bool title)
    {
        pattern = pattern.Trim();
        if (title && string.Equals(pattern, "{" + ReadOut("Titel") + "}", StringComparison.OrdinalIgnoreCase))
            return ""; // from the name
        return Regex.Replace(pattern, @"\{([^{}]*)\}", m => "{" + WithoutSuffix(m.Groups[1].Value) + "}");
    }

    public static string Insert(string pattern, Dictionary<string, string> values, int length)
    {
        string value;
        return Insert(pattern, x => values.TryGetValue(x, out value) ? value : "", length);
    }

    // If a value is missing, no double spaces and no dashes at the edges are left over
    public static string Insert(string pattern, Func<string, string> values, int length)
    {
        const string empty = "\0"; // remembers where something is missing
        const string line = "[-–_,/]";
        string t = Regex.Replace(
            pattern,
            @"\{([^{}]*)\}",
            m =>
            {
                string value = values(m.Groups[1].Value);
                return string.IsNullOrWhiteSpace(value) ? empty : value;
            }
        );
        for (string before = null; before != t; )
        {
            before = t;
            t = Regex.Replace(t, @"\(\s*\0\s*\)|\[\s*\0\s*\]", empty);
            t = Regex.Replace(t, @"(^|" + line + @")\s*\0\s*" + line, "$1");
            t = Regex.Replace(t, line + @"\s*\0\s*$", "");
        }
        t = Regex.Replace(t.Replace(empty, ""), @"\s+", " ").Trim(' ', '-', '_', ',');
        if (t.Length <= length)
            return t;
        // The number must not be cut off, otherwise two documents would have the same name: rather shorten the longest value
        int tooMany = t.Length - length;
        var longest = In(pattern)
            .Where(x => !string.Equals(x, "Zähler", StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(x => (values(x) ?? "").Length)
            .FirstOrDefault();
        if (Has(pattern, "Zähler") && longest != null && values(longest).Length > tooMany)
            return Insert(
                pattern,
                x => x == longest ? values(x).Substring(0, values(x).Length - tooMany).TrimEnd() : values(x),
                length
            );
        return t.Substring(0, length).TrimEnd();
    }
}
