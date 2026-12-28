// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// What documents are filled in with: patterns for name and title, date, fixed values and rules. Usable without a window
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

// If one of these words is in the text, the rest is entered
public class Rule
{
    // Separated by commas, one of them is enough. * = any rest of a word, … = up to 40 characters in between
    public string Wort = "";
    public string Art = "";
    public string Korrespondent = "";
    public string Typ = "";
    public string[] Tags = new string[0];
    public string Ersatz; // what counts as the period if none was read, see below. null = nothing, as in rules of older versions
    public string Titel; // pattern of its own, null = the one for all

    public const string MonthOfDate = "monat";
    public const string MonthBefore = "vormonat";
    public const string YearOfDate = "jahr";

    Regex regex;
    string regexFrom;

    string[] Words()
    {
        return Wort.Split(',', ';').Select(x => x.Trim()).Where(x => x != "").ToArray();
    }

    // Without the edges, so it can be used inside other patterns
    public string Pattern()
    {
        return "(?:" + string.Join("|", Words().Select(Translate)) + ")";
    }

    static string Translate(string word)
    {
        var s = new StringBuilder();
        foreach (Match m in Regex.Matches(word, @"\s*(?:…|\.\.\.)\s*|\s+|."))
        {
            string t = m.Value.Trim();
            s.Append(
                t == "" ? @"\s+"
                : t == "*" ? @"\w*"
                : t == "…" || t == "..." ? ".{0,40}"
                : Regex.Escape(t)
            );
        }
        return (char.IsDigit(word[0]) ? @"(?<!\d)" : "") + s + (char.IsDigit(word[word.Length - 1]) ? @"(?!\d)" : "");
    }

    public bool Fits(string text)
    {
        if (text == "" || Error() != null)
            return false;
        if (regexFrom != Wort)
        {
            regex = new Regex(@"(?<!\p{L})" + Pattern() + @"(?!\p{L})", RegexOptions.IgnoreCase);
            regexFrom = Wort;
        }
        return regex.IsMatch(text);
    }

    public bool Empty()
    {
        return (Wort + Art + Korrespondent + Typ + Ersatz + Titel).Trim() == "" && Tags.Length == 0;
    }

    // What is wrong, otherwise null. "*" alone would match everything
    public string Error()
    {
        var words = Words();
        if (words.Length == 0)
            return Lang.T("A rule is missing the word to look for.");
        var shortText = words.FirstOrDefault(x => x.Count(char.IsLetterOrDigit) < 2);
        return shortText != null
            ? Lang.T("“{0}” is too short as a word in a rule.", shortText)
            : Presets.Error(Titel ?? "", true);
    }

    public Rule Copy()
    {
        return new Rule
        {
            Wort = Wort,
            Art = Art,
            Korrespondent = Korrespondent,
            Typ = Typ,
            Tags = Tags.ToArray(),
            Ersatz = Ersatz,
            Titel = Titel,
        };
    }

    // word | kind | type | tags | what counts as the period if none was read; the more specific first
    public static Rule[] BuiltIn()
    {
        return FromLines(
            @"nebenkostenabrechnung|Nebenkostenabrechnung|Abrechnung|Wohnung
betriebskostenabrechnung|Nebenkostenabrechnung|Abrechnung|Wohnung
heizkostenabrechnung|Heizkostenabrechnung|Abrechnung|Wohnung
stromabrechnung|Stromabrechnung|Abrechnung|Wohnung
gehaltsabrechnung, lohnabrechnung, entgeltabrechnung, verdienstabrechnung, bezügeabrechnung, abrechnung der brutto…bezüge|Gehaltsabrechnung|Abrechnung|Arbeit|monat
jahresabrechnung|Jahresabrechnung|Abrechnung|
mietvertrag|Mietvertrag|Vertrag|Wohnung
arbeitsvertrag|Arbeitsvertrag|Vertrag|Arbeit
kaufvertrag|Kaufvertrag|Vertrag|
versicherungsschein|Versicherungsschein|Vertrag|Versicherung
beitragsrechnung|Beitragsrechnung||Versicherung,Rechnung
einkommensteuer*bescheid|Einkommensteuerbescheid|Bescheid|Steuern
bescheid für … einkommensteuer, bescheid über … einkommensteuer|Einkommensteuerbescheid|Bescheid|Steuern
lohnsteuerbescheinigung|Lohnsteuerbescheinigung|Bescheinigung|Steuern
meldebescheinigung … sozialversicherung, meldung … sozialversicherung|Meldebescheinigung Sozialversicherung|Bescheinigung|Arbeit
kindergeld|Kindergeld|Bescheid|Kindergeld
rentenbescheid|Rentenbescheid|Bescheid|Rente
renteninformation|Renteninformation||Rente
kontoauszug|Kontoauszug|Kontoauszug|Bank
arbeitszeugnis|Arbeitszeugnis|Zeugnis|Arbeit
geburtsurkunde, heiratsurkunde, eheurkunde, sterbeurkunde|Urkunde|Urkunde|Standesamt
zeugnis|Zeugnis|Zeugnis|Schule
kündigung, kündigungsbestätigung|Kündigung|Kündigung|
garantiekarte, garantieschein, garantieurkunde, garantieerklärung, garantiezertifikat|Garantie||
mahnung|Mahnung||
rechnung|Rechnung||Rechnung
angebot|Angebot||
bescheid|Bescheid|Bescheid|"
        );
    }

    public static Rule[] FromLines(string lines)
    {
        return lines
            .Replace("\r", "")
            .Split('\n')
            .Select(z => z.Split('|'))
            .Select(z => new Rule
            {
                Wort = z[0],
                Art = z[1],
                Typ = z[2],
                Tags = z[3].Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries),
                Ersatz = z.Length > 4 ? z[4] : null,
            })
            .ToArray();
    }
}

// What differs per Paperless. Never changed, only replaced
public class Defaults
{
    public const string Text = "text"; // suggest from the text
    public const string Fixed = "fest";
    public const string Empty = "leer";

    static readonly Rule[] builtIn = Rule.BuiltIn();

    public string KorrespondentArt = Text;
    public string Korrespondent = "";
    public string TypArt = Text;
    public string Typ = "";
    public string TagsArt = Text;
    public string[] TagsImmer = new string[0];
    public Rule[] Eigene = new Rule[0]; // apply before the built-in ones
    public Rule[] Geaendert; // the built-in ones if someone changed something, otherwise null

    public Rule[] CurrentBuiltIn()
    {
        return Geaendert ?? builtIn;
    }

    public string Content()
    {
        return new JavaScriptSerializer().Serialize(this);
    }

    public bool AsAtStart()
    {
        return Content() == new Defaults().Content();
    }

    // From a file: missing and unknown values count as at the start
    public static Defaults Read(object from)
    {
        try
        {
            var v = new JavaScriptSerializer().ConvertToType<Defaults>(from);
            return v == null ? new Defaults() : v.Clean();
        }
        catch (Exception)
        {
            return new Defaults();
        }
    }

    // Without empty rows and missing values
    public Defaults Clean()
    {
        var own = Clean(Eigene) ?? new Rule[0];
        var all = Clean(Geaendert);
        Func<Rule[], string> content = x => new JavaScriptSerializer().Serialize(x);
        return new Defaults
        {
            KorrespondentArt = KorrespondentArt ?? Text,
            Korrespondent = (Korrespondent ?? "").Trim(),
            TypArt = TypArt ?? Text,
            Typ = (Typ ?? "").Trim(),
            TagsArt = TagsArt ?? Text,
            TagsImmer = (TagsImmer ?? new string[0]).Where(x => x != null).ToArray(),
            Eigene = own,
            Geaendert = all == null || content(all) == content(builtIn) ? null : all,
        };
    }

    static Rule[] Clean(Rule[] rules)
    {
        return rules == null
            ? null
            : rules
                .Where(x => x != null)
                .Select(x => new Rule
                {
                    Wort = (x.Wort ?? "").Trim(),
                    Art = (x.Art ?? "").Trim(),
                    Korrespondent = (x.Korrespondent ?? "").Trim(),
                    Typ = (x.Typ ?? "").Trim(),
                    Tags = (x.Tags ?? new string[0]).Where(t => t != null).ToArray(),
                    Ersatz = string.IsNullOrWhiteSpace(x.Ersatz) ? null : x.Ersatz.Trim(),
                    Titel = string.IsNullOrWhiteSpace(x.Titel) ? null : x.Titel.Trim(),
                })
                .Where(x => !x.Empty())
                .ToArray();
    }
}

// Everything together. Every document remembers its own, so changed settings only apply to open ones on request.
// Never changed, only replaced
public class Presets
{
    public const string InitialName = "{Datum} {Korrespondent} {Art} {Zeitraum} {Lage}";

    // For Paperless: date and correspondent are fields of their own there, in the title they would appear twice
    public const string RecommendedName = "{Datum} {Korrespondent} {Art} {Zeitraum}";
    public const string RecommendedTitle = "{Art} {Zeitraum}";

    // What the settings contain after a new installation
    public static readonly Dictionary<string, string> Recommended = new Dictionary<string, string>
    {
        { "vorschlagname", RecommendedName },
        { "vorschlagtitel", RecommendedTitle },
        { "vorschlagzeitraum", "name,titel" },
    };
    public const string DateText = "text";
    public const string DateScan = "scan";
    public const string DateEmpty = "leer";

    public static readonly string[] ForName =
    {
        "Datum",
        "Jahr",
        "Monat",
        "Tag",
        "Korrespondent",
        "Typ",
        "Art",
        "Zeitraum",
        "Zeitraum Jahr",
        "Zeitraum Monat",
        "Lage",
        "Zähler",
        "Seiten",
        "Von",
        "Bis",
    };
    public static readonly string[] ForTitle = new[] { "Name" }.Concat(ForName).ToArray();

    public string Name = InitialName;
    public string Titel = ""; // empty = from the name, without date and correspondent
    public string Datum = DateText;

    // {Zeitraum} used to be only the year of a statement. Patterns from back then still give exactly the same (false)
    public bool NameGenau;
    public bool TitelGenau;
    public string Verbindung; // which Paperless the defaults belong to
    public Defaults Vorgaben = new Defaults();
    public Remembered.Learned[] Gemerkt; // what was sent to this Paperless before, null = nothing

    static bool Contains(string pattern, params string[] placeholders)
    {
        return placeholders.Any(x => pattern.IndexOf("{" + x + "}", StringComparison.OrdinalIgnoreCase) >= 0);
    }

    // Then there is only something if a kind or a correspondent was recognized, too: "2024-12-16" alone is not a name
    public static bool NeedsKind(string pattern)
    {
        return Contains(pattern, "Art", "Zeitraum", "Zeitraum Jahr", "Zeitraum Monat", "Lage");
    }

    // What is wrong with a pattern, otherwise null
    public static string Error(string pattern, bool title)
    {
        var allowed = title ? ForTitle : ForName;
        foreach (Match m in Regex.Matches(pattern, @"\{([^{}]*)\}"))
        {
            string x = m.Groups[1].Value;
            if (allowed.Contains(x, StringComparer.OrdinalIgnoreCase))
                continue;
            if (ForTitle.Contains(x, StringComparer.OrdinalIgnoreCase))
                return Lang.T("The placeholder {0} only works in the title.", BulkEdit.Shown(m.Value));
            if (BulkEdit.Exists(x))
                return Lang.T("The placeholder {0} only works in “Edit many”.", BulkEdit.Shown(m.Value));
            return Lang.T(
                "The placeholder {0} does not exist. Possible are: {1}",
                m.Value,
                BulkEdit.Shown(string.Join(" ", allowed.Select(y => "{" + y + "}")))
            );
        }
        return Regex.Replace(pattern, @"\{[^{}]*\}", "").IndexOfAny(new[] { '{', '}' }) >= 0
            ? Lang.T("There is a stray curly bracket. Placeholders look like this: {0}", BulkEdit.Shown("{Datum}"))
            : null;
    }

    // Title from the pattern with what is in the document now; empty = not possible
    public string TitleFor(DocFields f, Suggestion v, int pages, Func<string[]> fromTo = null)
    {
        string name = FileNames.WithoutPdf(f.Name);
        string pattern = v.RegelTitel ?? Titel;
        if (pattern == "" || NeedsKind(pattern) && v.Art == "" || name == "" && Contains(pattern, "Name"))
            return "";
        var values = Values(f.Datum, f.Korrespondent, f.Typ, v, pages, TitelGenau || v.RegelTitel != null);
        AddFromTo(values, fromTo != null && Contains(pattern, "Von", "Bis") ? fromTo() : null);
        values["Name"] = name;
        return BulkEdit.Insert(pattern, values, 128);
    }

    public string NameFor(string date, string correspondent, string type, Suggestion v, int pages, string[] fromTo = null)
    {
        if (NeedsKind(Name) && v.Art == "" && correspondent == "")
            return "";
        var values = Values(date, correspondent, type, v, pages, NameGenau);
        AddFromTo(values, fromTo);
        // not shortened and without tidying up, as it always was
        return Name == InitialName
            ? string.Join(" ", new[] { values["Datum"], correspondent, v.Art, v.Zeitraum, v.Lage }.Where(x => x != ""))
            : BulkEdit.Insert(Name, values, 120);
    }

    static void AddFromTo(Dictionary<string, string> values, string[] fromTo)
    {
        values["Von"] = fromTo == null ? "" : fromTo[0];
        values["Bis"] = fromTo == null ? "" : fromTo[1];
    }

    static Dictionary<string, string> Values(string date, string correspondent, string type, Suggestion v, int pages, bool exact)
    {
        string iso = FileNames.DateIso(date) ?? "";
        var period = v.Period(date);
        return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "Datum", iso },
            { "Jahr", iso == "" ? "" : iso.Substring(0, 4) },
            { "Monat", iso == "" ? "" : iso.Substring(5, 2) },
            { "Tag", iso == "" ? "" : iso.Substring(8, 2) },
            { "Korrespondent", correspondent },
            { "Typ", type },
            { "Art", v.Art },
            { "Zeitraum", exact ? v.PeriodExact(date) : v.Zeitraum },
            { "Zeitraum Jahr", period[0] },
            { "Zeitraum Monat", period[1] },
            { "Lage", v.Lage },
            { "Zähler", BulkEdit.Shown("{Zähler}") }, // the number comes when saving or sending
            { "Seiten", pages.ToString() },
        };
    }
}
