// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// Documents and their pages
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Media.Imaging;

public class Page
{
    public string Before; // image before straightening
    public bool Checked; // already checked once whether it is skewed
    public string Source = ""; // e.g. "2. Scan" or "1. PDF"
    public string Pair; // merged from two PDFs, e.g. "1. PDF + 2. PDF", otherwise null
    public int Sequence; // its number within the stack, 0 = not determined yet

    // What was scanned together or merged as fronts and backs
    public string Push
    {
        get { return Pair ?? Source; }
    }

    HashSet<string> words;
    HashSet<string> figures;
    string stamp; // "3" for "Seite 3 von 8", otherwise null
    string takenApart;

    // words and numbers of the page, for comparing
    void TakeApart()
    {
        if (takenApart == Content)
            return;
        takenApart = Content;
        string text = (Content ?? "").ToLower();
        words = new HashSet<string>(Regex.Matches(text, @"\p{L}{3,}").Cast<Match>().Select(m => m.Value));
        figures = new HashSet<string>(Regex.Matches(text, @"\d+(?:[.,]\d+)*").Cast<Match>().Select(m => m.Value));
        var found = Stamp.Match(Content ?? "");
        stamp = found.Success ? found.Groups[1].Value : null;
    }

    // Same sheet scanned again? Single reading errors are allowed; other amounts, numbers or dates mean: a similar letter, but not the same
    static readonly Regex Stamp = new Regex(@"\b(?:Seite|Blatt)\s*(\d+)\s*(?:von|/)\s*\d+", RegexOptions.IgnoreCase);

    public bool Matches(Page s)
    {
        if (Content == null || s.Content == null)
            return false;
        TakeApart();
        s.TakeApart();
        int here = words.Count;
        int there = s.words.Count;
        if (
            Math.Min(here, there) + Math.Min(figures.Count, s.figures.Count) < 8
            || Math.Min(here, there) < 0.8 * Math.Max(here, there)
        )
            return false;
        if (stamp != null && s.stamp != null && stamp != s.stamp)
            return false;
        // Numbers first: there are fewer of them than words, and they almost always differ
        int mostNumbers = Math.Max(figures.Count, s.figures.Count);
        if (mostNumbers - figures.Count(s.figures.Contains) > Math.Max(1, 0.15 * mostNumbers))
            return false;
        int sameWords = words.Count(s.words.Contains);
        return sameWords >= 0.8 * (here + there - sameWords);
    }

    public string Pdf;
    public string Jpg;
    public string Scanned = DateTime.Today.ToString("dd.MM.yyyy"); // or opened
    public string Text;
    public string Content;
    public string Codes; // what barcodes contain, one per line. Only read if the user has separator sheets of their own
    public bool SeparatorOnce; // the user chose it as one, only this time
    string separatorFrom;
    string separatorCodes;
    string[] separatorOwn;
    bool separator;

    // Read as a separator sheet, see SeparatorSheet.cs
    public bool IsSeparator
    {
        get
        {
            if (separatorFrom != Content || separatorCodes != Codes || separatorOwn != SeparatorSheet.Own)
            {
                separator = SeparatorSheet.Is(Content, Codes);
                separatorFrom = Content;
                separatorCodes = Codes;
                separatorOwn = SeparatorSheet.Own;
            }
            return separator || SeparatorOnce;
        }
    }
    public int Stack; // stack: number for backs, otherwise 0
    public int Number;
    public int Dpi = 300;
    public double Dark;
    public bool Omitted;
    public bool NoDuplicate; // looks like another one, but the user wants to keep both
    public BitmapSource Image;

    // page in the PDF or sheet in the scan, 0 = unknown
    public int Position
    {
        get
        {
            if (Source.EndsWith("PDF"))
                return Number + 1; // rescanned ones have -1
            var sheet = Regex.Match(Text ?? "", @"^Blatt (\d+) (vorne|hinten)$");
            return Source != "" && sheet.Success ? int.Parse(sheet.Groups[1].Value) : 0;
        }
    }

    // Text is saved and therefore always German, this is what is shown
    public string Label
    {
        get
        {
            string t = Text ?? "";
            var sheet = Regex.Match(t, @"^Blatt (\d+) (vorne|hinten)$");
            if (sheet.Success)
                return sheet.Groups[2].Value == "vorne"
                    ? Lang.T("Sheet {0} front", sheet.Groups[1].Value)
                    : Lang.T("Sheet {0} back", sheet.Groups[1].Value);
            var page = Regex.Match(t, @"^(Seite|Rückseite) (\d+)$");
            if (page.Success)
                return page.Groups[1].Value == "Seite"
                    ? Lang.T("Page {0}", page.Groups[2].Value)
                    : Lang.T("Back page {0}", page.Groups[2].Value);
            return t == FromGlass ? Lang.T("from the glass")
                : t == Rescanned ? Lang.T("rescanned")
                : t;
        }
    }
    public const string FromGlass = "vom Glas";
    public const string Rescanned = "nachgescannt";

    // "1. PDF, Seite 7" or "2. Scan, Blatt 3 hinten". For PDFs the page in the file, even after sorting
    public string Origin
    {
        get
        {
            string position = Source.EndsWith("PDF") ? Lang.T("Page {0}", Number + 1) : Label;
            return Source == "" ? position : Source + ", " + position;
        }
    }
}

public class Doc
{
    public string Name = "";
    public string Title = "";
    public string Date = "";
    public string Correspondent = "";
    public string Type = "";
    public List<string> Tags = new List<string>();
    public List<Page> Pages = new List<Page>();
    public bool DateByHand; // then the name no longer changes it
    public string NamePattern; // what "Mehrere bearbeiten" set it with, see BulkEdit.Track; otherwise null
    public string TitlePattern;
    public string Item; // id in the outbox
    public string OnTheWay; // id under which it is being put into the outbox right now; otherwise null
    public Page[] Sent;
    public Page[] Visible
    {
        get { return Pages.Where(x => !x.Omitted).ToArray(); }
    }
    public bool IsSent
    {
        get { return Sent != null && Sent.SequenceEqual(Visible); }
    }

    // First and last page in the original PDF, for scans the sheet. Empty if the pages come from several
    // or if the place of one is unknown, for example from the flatbed
    public string[] FromTo()
    {
        var positions = Visible.Select(x => x.Position).ToArray();
        return positions.Length == 0 || positions.Contains(0) || Visible.Select(x => x.Source).Distinct().Count() > 1
            ? new[] { "", "" }
            : new[] { positions.Min().ToString(), positions.Max().ToString() };
    }

    // Always a copy of its own, later changes to the document do not affect it
    public DocFields Fields
    {
        get
        {
            return new DocFields
            {
                Name = Name,
                Titel = Title,
                Datum = Date,
                Korrespondent = Correspondent,
                Typ = Type,
                Tags = Tags.ToArray(),
                DatumVonHand = DateByHand,
                NameMuster = NamePattern,
                TitelMuster = TitlePattern,
            };
        }
        set
        {
            Name = value.Name;
            Title = value.Titel;
            Date = value.Datum;
            Correspondent = value.Korrespondent;
            Type = value.Typ;
            Tags = value.Tags.ToList();
            DateByHand = value.DatumVonHand;
            NamePattern = value.NameMuster;
            TitlePattern = value.TitelMuster;
        }
    }

    // Only replace what still matches the last suggestion, so was not changed by hand
    public Suggestion LastSuggestion = new Suggestion();
    public Presets Presets; // suggestions follow these settings; null = none yet

    public void Suggest(Suggestion v)
    {
        if (Name == LastSuggestion.Name)
            Name = v.Name;
        if (Date == LastSuggestion.Datum)
            Date = v.Datum;
        if (Correspondent == LastSuggestion.Korrespondent)
            Correspondent = v.Korrespondent;
        if (Type == LastSuggestion.Typ)
            Type = v.Typ;
        if (Tags.SequenceEqual(LastSuggestion.Tags))
            Tags = v.Tags.ToList();
        LastSuggestion = v;
    }

    // For "Rückgängig": a new suggestion is made afterwards, because pages and text may have changed since
    public void SetSuggestion(Suggestion v, Presets presets)
    {
        LastSuggestion = v;
        Presets = presets;
        suggestionFrom = null;
    }

    // Renew the suggestion, but only if pages, text, lists or settings have changed since the last time
    object[] suggestionFrom;

    public void RenewSuggestion(string[] correspondents, string[] types, string[] tags, bool withoutPaperless = false)
    {
        var visible = Visible;
        string scanTag = visible.Select(x => x.Scanned).FirstOrDefault() ?? "";
        var presets = Presets ?? new Presets();
        var fromTo = FromTo();
        var texts = visible.Select(x => x.Content).Where(x => x != null).ToList();
        var from = texts
            .Concat(new[] { "\n" })
            .Concat(correspondents)
            .Concat(new[] { "\n" })
            .Concat(types)
            .Concat(new[] { "\n" })
            .Concat(tags)
            .Concat(new object[] { Presets, visible.Length, scanTag, withoutPaperless, fromTo[0], fromTo[1] })
            .ToArray();
        if (suggestionFrom != null && suggestionFrom.SequenceEqual(from))
            return;
        suggestionFrom = from;
        Suggest(Suggestion.Make(texts, correspondents, types, tags, presets, visible.Length, scanTag, withoutPaperless, fromTo));
    }

    public bool Changed
    {
        get
        {
            return Title != ""
                || Name != LastSuggestion.Name
                || Date != LastSuggestion.Datum
                || Correspondent != LastSuggestion.Korrespondent
                || Type != LastSuggestion.Typ
                || !Tags.SequenceEqual(LastSuggestion.Tags);
        }
    }

    public void Forget()
    {
        Name = Title = Date = Correspondent = Type = "";
        Tags = new List<string>();
        DateByHand = false;
        NamePattern = TitlePattern = null;
        SetSuggestion(new Suggestion(), null);
    }

    public void ByHand(Doc d)
    {
        if (d.Correspondent != d.LastSuggestion.Korrespondent)
            Correspondent = d.Correspondent;
        if (d.Type != d.LastSuggestion.Typ)
            Type = d.Type;
        if (!d.Tags.SequenceEqual(d.LastSuggestion.Tags))
            Tags = d.Tags.ToList();
    }
}

public enum ImportKind
{
    Finished,
    Fronts,
    Backs,
    Both,
}
